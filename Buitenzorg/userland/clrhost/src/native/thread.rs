//! `pthread_*`, `sem_*` and `sched_*` over the kernel's threads and futexes.
//!
//! The objects are the program's memory, laid out as glibc's are where that
//! shows: all zeros is a ready one, and a mutex says at byte 16 what kind it
//! is (the static initialisers do).

use alloc::boxed::Box;
use alloc::collections::BTreeMap;
use alloc::vec::Vec;
use core::ffi::{c_int, c_void};
use core::sync::atomic::{AtomicI32, AtomicU32, AtomicU64, Ordering::{AcqRel, Acquire, Relaxed, Release}};

use rustclr_thread::sync::Mutex;

use super::libc::{functions, Function};
use super::{time, tls};
use crate::{sys, threads};

const EPERM: c_int = 1;
const ESRCH: c_int = 3;
const EAGAIN: c_int = 11;
const EBUSY: c_int = 16;
const EINVAL: c_int = 22;
const EDEADLK: c_int = 35;
const ETIMEDOUT: c_int = 110;

/// Sleeps while `word` is `expected`; false when the time (in nanoseconds,
/// `None` = for ever) was up.
fn wait(word: &AtomicU32, expected: u32, ns: Option<u64>) -> bool {
    if ns == Some(0) {
        return false;
    }
    sys::syscall(threads::FUTEX_WAIT_TIMEOUT, word.as_ptr() as u64, expected as u64, ns.unwrap_or(0)) != 1
}

fn wake(word: &AtomicU32, count: u32) {
    sys::syscall(threads::FUTEX_WAKE, word.as_ptr() as u64, count as u64, 0);
}

/// What is left until `at` on the clock `clock`; `None` for no end.
unsafe fn until(at: *const [i64; 2], clock: c_int) -> Option<u64> {
    let [s, ns] = *at.as_ref()?;
    let [now_s, now_ns] = time::now(clock);
    Some((s.saturating_sub(now_s)).saturating_mul(1_000_000_000).saturating_add(ns - now_ns).max(0) as u64)
}

// -- mutexes ----------------------------------------------------------------

#[repr(C)]
struct Lock {
    /// 0 free, 1 held, 2 held and somebody waits.
    state: AtomicU32,
    count: AtomicU32,
    owner: AtomicU64,
    kind: AtomicI32,
}

const RECURSIVE: i32 = 1;
const CHECKED: i32 = 2;

unsafe fn acquire(m: &Lock, end: *const [i64; 2], only_try: bool) -> c_int {
    let kind = m.kind.load(Relaxed) & 3;
    // Whose it is matters to these two only.
    let me = if kind == RECURSIVE || kind == CHECKED { tls::id() } else { 0 };
    if me != 0 && m.state.load(Relaxed) != 0 && m.owner.load(Relaxed) == me {
        if kind == RECURSIVE {
            m.count.fetch_add(1, Relaxed);
            return 0;
        }
        return if only_try { EBUSY } else { EDEADLK };
    }
    if m.state.compare_exchange(0, 1, Acquire, Relaxed).is_err() {
        if only_try {
            return EBUSY;
        }
        let mut spins = 0;
        while m.state.swap(2, Acquire) != 0 {
            spins += 1;
            if spins < 32 {
                core::hint::spin_loop();
                continue;
            }
            if !wait(&m.state, 2, until(end, 0)) {
                return ETIMEDOUT;
            }
        }
    }
    if me != 0 {
        m.owner.store(me, Relaxed);
        m.count.store(1, Relaxed);
    }
    0
}

fn unlock(m: &Lock) -> c_int {
    let kind = m.kind.load(Relaxed) & 3;
    if kind == RECURSIVE || kind == CHECKED {
        if kind == CHECKED && m.owner.load(Relaxed) != tls::id() {
            return EPERM;
        }
        if m.count.fetch_sub(1, Relaxed) > 1 {
            return 0;
        }
        m.owner.store(0, Relaxed);
    }
    if m.state.swap(0, Release) == 2 {
        wake(&m.state, 1);
    }
    0
}

unsafe extern "C" fn pthread_mutex_init(m: *mut Lock, attr: *const i32) -> c_int {
    let kind = attr.as_ref().map_or(0, |a| *a);
    m.write(Lock { state: AtomicU32::new(0), count: AtomicU32::new(0), owner: AtomicU64::new(0), kind: AtomicI32::new(kind) });
    0
}
unsafe extern "C" fn pthread_mutex_lock(m: *mut Lock) -> c_int {
    acquire(&*m, core::ptr::null(), false)
}
unsafe extern "C" fn pthread_mutex_trylock(m: *mut Lock) -> c_int {
    acquire(&*m, core::ptr::null(), true)
}
unsafe extern "C" fn pthread_mutex_timedlock(m: *mut Lock, end: *const [i64; 2]) -> c_int {
    acquire(&*m, end, false)
}
unsafe extern "C" fn pthread_mutex_unlock(m: *mut Lock) -> c_int {
    unlock(&*m)
}
unsafe extern "C" fn pthread_mutexattr_init(a: *mut i32) -> c_int {
    *a = 0;
    0
}
unsafe extern "C" fn pthread_mutexattr_settype(a: *mut i32, kind: c_int) -> c_int {
    if !(0..=3).contains(&kind) {
        return EINVAL;
    }
    *a = kind;
    0
}
unsafe extern "C" fn pthread_mutexattr_gettype(a: *const i32, kind: *mut c_int) -> c_int {
    *kind = *a;
    0
}
/// Objects that hold nothing, and attributes that make no difference here.
extern "C" fn nothing_to_do() -> c_int {
    0
}

// -- condition variables ----------------------------------------------------

#[repr(C)]
struct Condition {
    /// Counts the wake-ups.
    turn: AtomicU32,
    clock: AtomicI32,
}

unsafe fn sleep_on(c: &Condition, m: *mut Lock, end: *const [i64; 2], clock: c_int) -> c_int {
    let turn = c.turn.load(Acquire);
    unlock(&*m);
    let left = until(end, clock);
    let in_time = wait(&c.turn, turn, left);
    acquire(&*m, core::ptr::null(), false);
    if in_time || c.turn.load(Relaxed) != turn { 0 } else { ETIMEDOUT }
}

unsafe extern "C" fn pthread_cond_init(c: *mut Condition, attr: *const i32) -> c_int {
    c.write(Condition { turn: AtomicU32::new(0), clock: AtomicI32::new(attr.as_ref().map_or(0, |a| *a)) });
    0
}
unsafe extern "C" fn pthread_condattr_setclock(a: *mut i32, clock: c_int) -> c_int {
    *a = clock;
    0
}
unsafe extern "C" fn pthread_cond_wait(c: *mut Condition, m: *mut Lock) -> c_int {
    sleep_on(&*c, m, core::ptr::null(), 0)
}
unsafe extern "C" fn pthread_cond_timedwait(c: *mut Condition, m: *mut Lock, end: *const [i64; 2]) -> c_int {
    sleep_on(&*c, m, end, (*c).clock.load(Relaxed))
}
unsafe extern "C" fn pthread_cond_clockwait(c: *mut Condition, m: *mut Lock, clock: c_int, end: *const [i64; 2]) -> c_int {
    sleep_on(&*c, m, end, clock)
}
unsafe extern "C" fn pthread_cond_signal(c: *mut Condition) -> c_int {
    (*c).turn.fetch_add(1, Release);
    wake(&(*c).turn, 1);
    0
}
unsafe extern "C" fn pthread_cond_broadcast(c: *mut Condition) -> c_int {
    (*c).turn.fetch_add(1, Release);
    wake(&(*c).turn, u32::MAX);
    0
}

// -- locks with readers -----------------------------------------------------

/// `state`: how many read, or this for one that writes.
const WRITER: u32 = u32::MAX;

unsafe extern "C" fn pthread_rwlock_init(l: *mut AtomicU32, _attr: *const c_void) -> c_int {
    (*l).store(0, Release);
    0
}
unsafe extern "C" fn pthread_rwlock_tryrdlock(l: *mut AtomicU32) -> c_int {
    match (*l).fetch_update(Acquire, Relaxed, |n| (n < WRITER - 1).then(|| n + 1)) {
        Ok(_) => 0,
        Err(_) => EBUSY,
    }
}
unsafe extern "C" fn pthread_rwlock_rdlock(l: *mut AtomicU32) -> c_int {
    while pthread_rwlock_tryrdlock(l) != 0 {
        wait(&*l, WRITER, None);
    }
    0
}
unsafe extern "C" fn pthread_rwlock_trywrlock(l: *mut AtomicU32) -> c_int {
    (*l).compare_exchange(0, WRITER, Acquire, Relaxed).map_or(EBUSY, |_| 0)
}
unsafe extern "C" fn pthread_rwlock_wrlock(l: *mut AtomicU32) -> c_int {
    loop {
        match (*l).compare_exchange(0, WRITER, Acquire, Relaxed) {
            Ok(_) => return 0,
            Err(now) => wait(&*l, now, None),
        };
    }
}
unsafe extern "C" fn pthread_rwlock_unlock(l: *mut AtomicU32) -> c_int {
    let last = match (*l).load(Relaxed) {
        WRITER => {
            (*l).store(0, Release);
            true
        }
        // A writer waits for one exact number of readers: tell it of each.
        _ => (*l).fetch_sub(1, AcqRel) > 0,
    };
    if last {
        wake(&*l, u32::MAX);
    }
    0
}

// -- once, keys -------------------------------------------------------------

unsafe extern "C" fn pthread_once(o: *mut AtomicU32, f: extern "C" fn()) -> c_int {
    loop {
        match (*o).compare_exchange(0, 1, Acquire, Acquire) {
            Ok(_) => {
                f();
                (*o).store(2, Release);
                wake(&*o, u32::MAX);
                return 0;
            }
            Err(2) => return 0,
            Err(_) => wait(&*o, 1, None),
        };
    }
}

/// By number, what to call with a thread's value when it ends. A number is
/// not given out twice, so no thread can have an old value under a new key.
static KEYS: Mutex<Vec<Option<extern "C" fn(usize)>>> = Mutex::new(Vec::new());

pub fn destructor(key: usize) -> Option<extern "C" fn(usize)> {
    KEYS.lock().unwrap().get(key).copied().flatten()
}

unsafe extern "C" fn pthread_key_create(key: *mut u32, f: Option<extern "C" fn(usize)>) -> c_int {
    let mut keys = KEYS.lock().unwrap();
    if keys.len() >= 4096 {
        return EAGAIN;
    }
    *key = keys.len() as u32;
    keys.push(f);
    0
}
extern "C" fn pthread_key_delete(key: u32) -> c_int {
    match KEYS.lock().unwrap().get_mut(key as usize) {
        Some(k) => {
            *k = None;
            0
        }
        None => EINVAL,
    }
}
extern "C" fn pthread_getspecific(key: u32) -> usize {
    tls::own().values.get(key as usize).copied().unwrap_or(0)
}
extern "C" fn pthread_setspecific(key: u32, value: usize) -> c_int {
    let key = key as usize;
    if key >= KEYS.lock().unwrap().len() {
        return EINVAL;
    }
    let values = &mut tls::own().values;
    if values.len() <= key {
        values.resize(key + 1, 0);
    }
    values[key] = value;
    0
}

// -- threads ----------------------------------------------------------------

/// What threads returned that nobody has asked for yet; `None` for one that
/// was detached, or still runs.
static RESULTS: Mutex<BTreeMap<u64, Option<usize>>> = Mutex::new(BTreeMap::new());

struct Start {
    run: extern "C" fn(usize) -> usize,
    arg: usize,
}

/// `pthread_attr_t` as we fill it.
#[repr(C)]
struct Attributes {
    detached: c_int,
    stack: usize,
}

/// glibc gives 8 MiB, untouched; ours is there from the start.
const STACK: usize = 2 << 20;

extern "C" fn begin(at: usize) {
    // SAFETY: `pthread_create` boxed it for this thread.
    let start = unsafe { Box::from_raw(at as *mut Start) };
    let result = (start.run)(start.arg);
    ended(result);
}

fn ended(result: usize) {
    if let Some(place) = RESULTS.lock().unwrap().get_mut(&tls::id()) {
        *place = Some(result);
    }
}

unsafe extern "C" fn pthread_create(thread: *mut u64, attr: *const Attributes, run: extern "C" fn(usize) -> usize, arg: usize) -> c_int {
    let (detached, stack) = attr.as_ref().map_or((false, STACK), |a| (a.detached == 1, a.stack.max(256 << 10)));
    let start = Box::into_raw(Box::new(Start { run, arg }));
    // Held until its number is noted: it may be over before we are back.
    let mut results = RESULTS.lock().unwrap();
    let id = threads::spawn(begin, start as usize, stack);
    if id == 0 {
        drop(Box::from_raw(start));
        return EAGAIN;
    }
    if !detached {
        results.insert(id, None);
    }
    drop(results);
    *thread = id;
    0
}

unsafe extern "C" fn pthread_join(thread: u64, result: *mut usize) -> c_int {
    if thread == tls::id() {
        return EDEADLK;
    }
    if !RESULTS.lock().unwrap().contains_key(&thread) {
        return ESRCH;
    }
    threads::join(thread);
    let value = RESULTS.lock().unwrap().remove(&thread).flatten().unwrap_or(0);
    if !result.is_null() {
        *result = value;
    }
    0
}

extern "C" fn pthread_detach(thread: u64) -> c_int {
    match RESULTS.lock().unwrap().remove(&thread) {
        Some(_) => 0,
        None => ESRCH,
    }
}

extern "C" fn pthread_exit(result: usize) -> ! {
    ended(result);
    // Its stack is not given back: nobody knows here where it began.
    tls::leave();
    sys::syscall(threads::THREAD_EXIT, 0, 0, 0);
    loop {}
}

extern "C" fn pthread_self() -> u64 {
    tls::id()
}
extern "C" fn pthread_equal(a: u64, b: u64) -> c_int {
    (a == b) as c_int
}
unsafe extern "C" fn pthread_attr_init(a: *mut Attributes) -> c_int {
    a.write(Attributes { detached: 0, stack: STACK });
    0
}
unsafe extern "C" fn pthread_attr_setdetachstate(a: *mut Attributes, detached: c_int) -> c_int {
    (*a).detached = detached;
    0
}
unsafe extern "C" fn pthread_attr_setstacksize(a: *mut Attributes, bytes: usize) -> c_int {
    (*a).stack = bytes;
    0
}
unsafe extern "C" fn pthread_attr_getstacksize(a: *const Attributes, bytes: *mut usize) -> c_int {
    *bytes = (*a).stack;
    0
}
extern "C" fn sched_yield() -> c_int {
    sys::syscall(threads::YIELD, 0, 0, 0);
    0
}

// -- semaphores -------------------------------------------------------------

fn failed(code: c_int) -> c_int {
    tls::errno().set(code);
    -1
}

unsafe extern "C" fn sem_init(s: *mut AtomicU32, _shared: c_int, value: u32) -> c_int {
    (*s).store(value, Release);
    0
}
unsafe extern "C" fn sem_trywait(s: *mut AtomicU32) -> c_int {
    match (*s).fetch_update(Acquire, Relaxed, |n| n.checked_sub(1)) {
        Ok(_) => 0,
        Err(_) => failed(EAGAIN),
    }
}
unsafe extern "C" fn sem_timedwait(s: *mut AtomicU32, end: *const [i64; 2]) -> c_int {
    while (*s).fetch_update(Acquire, Relaxed, |n| n.checked_sub(1)).is_err() {
        if !wait(&*s, 0, until(end, 0)) {
            return failed(ETIMEDOUT);
        }
    }
    0
}
unsafe extern "C" fn sem_wait(s: *mut AtomicU32) -> c_int {
    sem_timedwait(s, core::ptr::null())
}
unsafe extern "C" fn sem_post(s: *mut AtomicU32) -> c_int {
    (*s).fetch_add(1, Release);
    wake(&*s, 1);
    0
}
unsafe extern "C" fn sem_getvalue(s: *mut AtomicU32, value: *mut c_int) -> c_int {
    *value = (*s).load(Relaxed) as c_int;
    0
}

pub static FUNCTIONS: &[Function] = functions![
    pthread_mutex_init, pthread_mutex_lock, pthread_mutex_trylock, pthread_mutex_timedlock, pthread_mutex_unlock,
    pthread_mutexattr_init, pthread_mutexattr_settype, pthread_mutexattr_gettype,
    pthread_cond_init, pthread_cond_wait, pthread_cond_timedwait, pthread_cond_clockwait, pthread_cond_signal, pthread_cond_broadcast,
    pthread_condattr_setclock,
    pthread_rwlock_init, pthread_rwlock_rdlock, pthread_rwlock_tryrdlock, pthread_rwlock_wrlock, pthread_rwlock_trywrlock, pthread_rwlock_unlock,
    pthread_once, pthread_key_create, pthread_key_delete, pthread_getspecific, pthread_setspecific,
    pthread_create, pthread_join, pthread_detach, pthread_exit, pthread_self, pthread_equal,
    pthread_attr_init, pthread_attr_setdetachstate, pthread_attr_setstacksize, pthread_attr_getstacksize,
    sched_yield, "pthread_yield" => sched_yield,
    sem_init, sem_trywait, sem_timedwait, sem_wait, sem_post, sem_getvalue,
    "pthread_mutex_destroy" => nothing_to_do, "pthread_mutexattr_destroy" => nothing_to_do, "pthread_mutexattr_setpshared" => nothing_to_do,
    "pthread_mutexattr_setprotocol" => nothing_to_do, "pthread_mutexattr_setrobust" => nothing_to_do,
    "pthread_cond_destroy" => nothing_to_do, "pthread_condattr_destroy" => nothing_to_do, "pthread_condattr_setpshared" => nothing_to_do,
    "pthread_condattr_init" => pthread_mutexattr_init,
    "pthread_rwlock_destroy" => nothing_to_do, "pthread_rwlockattr_init" => nothing_to_do, "pthread_rwlockattr_destroy" => nothing_to_do,
    "pthread_attr_destroy" => nothing_to_do, "pthread_attr_setscope" => nothing_to_do, "pthread_attr_setguardsize" => nothing_to_do,
    "pthread_attr_setschedpolicy" => nothing_to_do, "pthread_attr_setschedparam" => nothing_to_do, "pthread_attr_setinheritsched" => nothing_to_do,
    "pthread_setname_np" => nothing_to_do, "pthread_sigmask" => nothing_to_do, "pthread_setcancelstate" => nothing_to_do,
    "pthread_setcanceltype" => nothing_to_do, "pthread_testcancel" => nothing_to_do, "pthread_atfork" => nothing_to_do,
    "sched_get_priority_min" => nothing_to_do, "sched_get_priority_max" => nothing_to_do, "sem_destroy" => nothing_to_do,
];
