/* Buitenzorg's POSIX layer: threads for musl's pthreads (THREAD_CREATE, and
 * the thread pointer of each). */
#include "bzposix.h"

__thread int *bz_clear_tid;

struct begin { int (*fn)(void *); void *arg; uint64_t tls; int *tid, *clear; };

static void enter(struct begin *b)
{
#if defined(__x86_64__)
    bz_syscall(BZN_THREAD_TLS, b->tls, 0, 0);
#elif defined(__aarch64__)
    __asm__ volatile("msr tpidr_el0, %0" : : "r"(b->tls));
#else
    __asm__ volatile("mv tp, %0" : : "r"(b->tls));
#endif
}

/* apart, so that nothing thread-local is looked up before enter() */
__attribute__((__noinline__, __noreturn__)) static void run(struct begin *b)
{
    bz_clear_tid = b->clear;
    if (b->tid) *b->tid = (int)bz_syscall(BZ_THREAD_SELF, 0, 0, 0);
    b->fn(b->arg);
    __bz_exit_thread(bz_clear_tid);
}

static void thread(struct begin *b)
{
    enter(b);
    __asm__ volatile("" : : : "memory");
    run(b);
}

/* musl's __clone(fn, stack, flags, arg, tid, thread pointer, clear) */
HID int __bz_clone(int (*fn)(void *), void *stack, int flags, void *arg, int *tid, void *tls, int *clear)
{
    (void)flags;
    uint64_t at = ((uint64_t)stack - sizeof(struct begin)) & -16ull;
    struct begin *b = (struct begin *)at;
    *b = (struct begin){ fn, arg, (uint64_t)tls, tid, clear };
#if defined(__x86_64__)
    at -= 8; /* as after a call */
#endif
    uint64_t id = bz_syscall(BZ_THREAD_CREATE, (uint64_t)thread, (uint64_t)b, at);
    if (BZ_IS_ERROR(id)) return -11; /* EAGAIN */
    return (int)id;
}

/* The end of a thread: tell the one that waits for `clear`, then stop. A
 * joiner may free this stack as soon as the word is 0, so from there on only
 * registers are used. __bz_unmapself frees the stack itself first. */
HID int *bz_clear_word(void) { return bz_clear_tid; }
#if defined(__x86_64__)
__asm__(".text\n.hidden __bz_exit_thread\n.global __bz_exit_thread\n.type __bz_exit_thread,@function\n__bz_exit_thread:\n"
        "  test %rdi, %rdi\n  jz 1f\n  movl $0, (%rdi)\n  mov $0x7fffffff, %esi\n  mov $20, %eax\n  syscall\n"
        "1: xor %edi, %edi\n  mov $18, %eax\n  syscall\n  ud2\n"
        ".hidden __bz_unmapself\n.global __bz_unmapself\n.type __bz_unmapself,@function\n__bz_unmapself:\n"
        "  mov %rdi, %r12\n  mov %rsi, %r13\n  and $-16, %rsp\n  call bz_clear_word\n  mov %rax, %r14\n"
        "  mov %r12, %rdi\n  mov %r13, %rsi\n  mov $15, %eax\n  syscall\n  mov %r14, %rdi\n  jmp __bz_exit_thread\n");
#elif defined(__aarch64__)
__asm__(".text\n.hidden __bz_exit_thread\n.global __bz_exit_thread\n.type __bz_exit_thread,%function\n__bz_exit_thread:\n"
        "  cbz x0, 1f\n  stlr wzr, [x0]\n  mov x1, #0x7fffffff\n  mov x8, #20\n  svc #0\n"
        "1: mov x0, #0\n  mov x8, #18\n  svc #0\n  brk #0\n"
        ".hidden __bz_unmapself\n.global __bz_unmapself\n.type __bz_unmapself,%function\n__bz_unmapself:\n"
        "  mov x19, x0\n  mov x20, x1\n  bl bz_clear_word\n  mov x21, x0\n"
        "  mov x0, x19\n  mov x1, x20\n  mov x8, #15\n  svc #0\n  mov x0, x21\n  b __bz_exit_thread\n");
#else
__asm__(".text\n.hidden __bz_exit_thread\n.global __bz_exit_thread\n.type __bz_exit_thread,%function\n__bz_exit_thread:\n"
        "  beqz a0, 1f\n  fence rw, w\n  sw zero, 0(a0)\n  li a1, 0x7fffffff\n  li a7, 20\n  ecall\n"
        "1: li a0, 0\n  li a7, 18\n  ecall\n  ebreak\n"
        ".hidden __bz_unmapself\n.global __bz_unmapself\n.type __bz_unmapself,%function\n__bz_unmapself:\n"
        "  mv s1, a0\n  mv s2, a1\n  call bz_clear_word\n  mv s3, a0\n"
        "  mv a0, s1\n  mv a1, s2\n  li a7, 15\n  ecall\n  mv a0, s3\n  tail __bz_exit_thread\n");
#endif
