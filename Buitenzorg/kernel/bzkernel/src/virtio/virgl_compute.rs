//! GPU compute through virgl (QEMU `virtio-gpu-gl`): the `compute` layer's
//! GEMV as an OpenGL 4.3 compute shader on the host, written in TGSI, the
//! shader language of the protocol (since 2026-12-23).
//!
//! A buffer is a shader storage buffer of the host. Bytes go in and out
//! through one bounce buffer of guest memory that backs all of them: a
//! transfer names the place in the buffer and the place in the guest memory
//! separately. The shader is one invocation per row, 64 to a group; it adds
//! up four columns at a time, so the columns must be a multiple of four.
//!
//! The commands run in a context of their own. The host marks a context broken
//! at the first error and drops everything sent to it afterwards, and a host
//! without compute shaders must not take the 3D drawing down with it. Errors
//! are not reported back, so the self-test (`compute::install_native`) decides
//! whether the backend is used.
//!
//! Lock order: `STATE`, then the GPU's lock (in `gpu::with`).

use alloc::format;
use alloc::string::String;
use alloc::vec::Vec;
use spin::Mutex;

use super::gpu;
use super::virgl::{push, shader};

const CTX: u32 = 2;
const RESOURCE_UNREF: u32 = 0x0102;
const RESOURCE_ATTACH_BACKING: u32 = 0x0106;
const GET_CAPSET_INFO: u32 = 0x0108;
const GET_CAPSET: u32 = 0x0109;
const CTX_CREATE: u32 = 0x0200;
const CTX_ATTACH_RESOURCE: u32 = 0x0202;
const CTX_DETACH_RESOURCE: u32 = 0x0203;
const RESOURCE_CREATE_3D: u32 = 0x0204;
const TRANSFER_TO_HOST_3D: u32 = 0x0205;
const TRANSFER_FROM_HOST_3D: u32 = 0x0206;

const SET_CONSTANT_BUFFER: u32 = 12;
const BIND_SHADER: u32 = 31;
const SET_SHADER_BUFFERS: u32 = 34;
const MEMORY_BARRIER: u32 = 36;
const LAUNCH_GRID: u32 = 37;

const SHADER_COMPUTE: u32 = 5;
const BIND_SHADER_BUFFER: u32 = 1 << 14;
const FMT_R8: u32 = 64;
const CAP_COMPUTE_SHADER: u32 = 1 << 7;

/// Resource ids, away from those of the 2D driver and `virgl.rs`.
const FIRST_RES: u32 = 0x4000_0000;
const H_GEMV: u32 = 1;
/// Rows of one work group.
const GROUP: u32 = 64;
const BOUNCE: usize = 256 << 10;
/// What every OpenGL 4.3 promises for one storage buffer.
const MAX_BYTES: usize = 128 << 20;

const GEMV: &str = "COMP
PROPERTY CS_FIXED_BLOCK_WIDTH 64
PROPERTY CS_FIXED_BLOCK_HEIGHT 1
PROPERTY CS_FIXED_BLOCK_DEPTH 1
DCL SV[0], THREAD_ID
DCL SV[1], BLOCK_ID
DCL CONST[0]
DCL BUFFER[0]
DCL BUFFER[1]
DCL BUFFER[2]
DCL TEMP[0..5]
IMM[0] UINT32 {64, 0, 16, 4}
IMM[1] FLT32 {0.0, 1.0, 0.0, 0.0}
  0: UMAD TEMP[0].x, SV[1].xxxx, IMM[0].xxxx, SV[0].xxxx
  1: USLT TEMP[2].x, TEMP[0].xxxx, CONST[0].xxxx
  2: UIF TEMP[2].xxxx
  3: UMUL TEMP[0].z, TEMP[0].xxxx, CONST[0].yyyy
  4: MOV TEMP[0].w, IMM[0].yyyy
  5: MOV TEMP[1], IMM[1].xxxx
  6: BGNLOOP
  7: USGE TEMP[2].x, TEMP[0].wwww, CONST[0].yyyy
  8: UIF TEMP[2].xxxx
  9: BRK
 10: ENDIF
 11: LOAD TEMP[3], BUFFER[0], TEMP[0].zzzz
 12: LOAD TEMP[4], BUFFER[1], TEMP[0].wwww
 13: MAD TEMP[1], TEMP[3], TEMP[4], TEMP[1]
 14: UADD TEMP[0].z, TEMP[0].zzzz, IMM[0].zzzz
 15: UADD TEMP[0].w, TEMP[0].wwww, IMM[0].zzzz
 16: ENDLOOP
 17: DP4 TEMP[1].x, TEMP[1], IMM[1].yyyy
 18: UMUL TEMP[5].x, TEMP[0].xxxx, IMM[0].wwww
 19: STORE BUFFER[2].x, TEMP[5].xxxx, TEMP[1].xxxx
 20: ENDIF
 21: END
";

struct State {
    phys: u64,
    bounce: *mut u8,
    /// Size of each buffer; a resource id is `FIRST_RES` + the place here.
    bufs: Vec<Option<usize>>,
}

// the bounce buffer is only touched under the lock
unsafe impl Send for State {}

static STATE: Mutex<Option<State>> = Mutex::new(None);

fn with<T>(f: impl FnOnce(&mut State) -> Result<T, &'static str>) -> Result<T, &'static str> {
    f(STATE.lock().as_mut().ok_or("virgl compute: not up")?)
}

fn command(kind: u32, args: &[u32]) -> Result<(), &'static str> {
    gpu::with(|g| g.ok_ctx(kind, CTX, args)).ok_or("no virtio GPU")?
}

fn submit(cs: &[u32]) -> Result<(), &'static str> {
    gpu::with(|g| g.submit3d(CTX, cs)).ok_or("no virtio GPU")?
}

fn size(st: &State, h: usize) -> Result<(u32, usize), &'static str> {
    let bytes = st.bufs.get(h.wrapping_sub(1)).copied().flatten().ok_or("no such buffer")?;
    Ok((FIRST_RES + h as u32, bytes))
}

fn alloc(bytes: usize) -> Result<usize, &'static str> {
    if bytes > MAX_BYTES {
        return Err("virgl compute: a buffer holds at most 128 MiB");
    }
    let bytes = bytes.next_multiple_of(16);
    with(|st| {
        let at = st.bufs.iter().position(|b| b.is_none()).unwrap_or(st.bufs.len());
        let res = FIRST_RES + at as u32 + 1;
        command(RESOURCE_CREATE_3D, &[res, 0, FMT_R8, BIND_SHADER_BUFFER, bytes as u32, 1, 1, 1, 0, 0, 0, 0])?;
        command(CTX_ATTACH_RESOURCE, &[res, 0])?;
        command(RESOURCE_ATTACH_BACKING, &[res, 1, st.phys as u32, (st.phys >> 32) as u32, BOUNCE as u32, 0])?;
        if at == st.bufs.len() {
            st.bufs.push(None);
        }
        st.bufs[at] = Some(bytes);
        Ok(at + 1)
    })
}

fn free(h: usize) {
    let _ = with(|st| {
        let (res, _) = size(st, h)?;
        st.bufs[h - 1] = None;
        command(CTX_DETACH_RESOURCE, &[res, 0])?;
        command(RESOURCE_UNREF, &[res, 0])
    });
}

/// box x, y, z, w, h, d; place in the guest memory (u64); resource; level,
/// stride, layer stride.
fn transfer(kind: u32, res: u32, off: usize, bytes: usize) -> Result<(), &'static str> {
    command(kind, &[off as u32, 0, 0, bytes as u32, 1, 1, 0, 0, res, 0, 0, 0])
}

fn write(h: usize, off: usize, data: &[u8]) -> Result<(), &'static str> {
    with(|st| {
        let (res, bytes) = size(st, h)?;
        if off + data.len() > bytes {
            return Err("out of range");
        }
        for (i, piece) in data.chunks(BOUNCE).enumerate() {
            unsafe { core::ptr::copy_nonoverlapping(piece.as_ptr(), st.bounce, piece.len()) };
            crate::arch::cpu::dma_sync(st.bounce as u64, piece.len());
            transfer(TRANSFER_TO_HOST_3D, res, off + i * BOUNCE, piece.len())?;
        }
        Ok(())
    })
}

fn read(h: usize, off: usize, out: &mut [u8]) -> Result<(), &'static str> {
    with(|st| {
        let (res, bytes) = size(st, h)?;
        if off + out.len() > bytes {
            return Err("out of range");
        }
        for (i, piece) in out.chunks_mut(BOUNCE).enumerate() {
            transfer(TRANSFER_FROM_HOST_3D, res, off + i * BOUNCE, piece.len())?;
            crate::arch::cpu::dma_sync(st.bounce as u64, piece.len());
            unsafe { core::ptr::copy_nonoverlapping(st.bounce, piece.as_mut_ptr(), piece.len()) };
        }
        Ok(())
    })
}

fn gemv(w: usize, x: usize, y: usize, rows: u32, cols: u32) -> Result<u64, &'static str> {
    if cols % 4 != 0 {
        return Err("cols not aligned");
    }
    with(|st| {
        let t0 = crate::arch::cpu::nanos();
        let mut cs = Vec::with_capacity(48);
        push(&mut cs, BIND_SHADER, 0, &[H_GEMV, SHADER_COMPUTE]);
        push(&mut cs, SET_CONSTANT_BUFFER, 0, &[SHADER_COMPUTE, 0, rows, cols * 4, 0, 0]);
        let mut p = alloc::vec![SHADER_COMPUTE, 0];
        for h in [w, x, y] {
            let (res, bytes) = size(st, h)?;
            p.extend_from_slice(&[0, bytes as u32, res]);
        }
        push(&mut cs, SET_SHADER_BUFFERS, 0, &p);
        push(&mut cs, LAUNCH_GRID, 0, &[GROUP, 1, 1, rows.div_ceil(GROUP), 1, 1, 0, 0]);
        push(&mut cs, MEMORY_BARRIER, 0, &[u32::MAX]);
        submit(&cs)?;
        // reading a result waits until the host's GPU is done
        transfer(TRANSFER_FROM_HOST_3D, size(st, y)?.0, 0, 4)?;
        Ok((crate::arch::cpu::nanos() - t0) / 1000)
    })
}

static NATIVE: crate::compute::Native = crate::compute::Native {
    name: "virgl (the host's OpenGL)",
    kind: bz_abi::compute_kind::VIRGL,
    row_align: 1,
    col_align: 4,
    alloc,
    free,
    write,
    read,
    gemv,
};

/// Offer the backend, if the machine has a virtio GPU with 3D. Returns the
/// line for the log.
pub fn install() -> Option<String> {
    if gpu::with(|g| g.virgl) != Some(true) {
        return None;
    }
    Some(match init() {
        Ok(renderer) => format!("{} on {}", crate::compute::install_native(&NATIVE), renderer),
        Err(e) => format!("[compute] virgl not used: {}", e),
    })
}

fn init() -> Result<String, &'static str> {
    // capset VIRGL2 says what the host's OpenGL can do
    let mut caps = Vec::new();
    for i in 0..4 {
        let Ok((_, r)) = gpu::with(|g| g.query(GET_CAPSET_INFO, &[i, 0], 3)).ok_or("no virtio GPU")? else { break };
        if r[0] == 2 {
            caps = gpu::with(|g| g.query(GET_CAPSET, &[2, r[1]], (r[2] as usize / 4).min(500))).ok_or("no virtio GPU")??.1;
        }
    }
    if caps.get(98).copied().unwrap_or(0) & CAP_COMPUTE_SHADER == 0 {
        return Err("the host's OpenGL has no compute shaders");
    }
    let renderer: String = caps.get(174..190).unwrap_or(&[]).iter().flat_map(|w| w.to_le_bytes()).take_while(|&b| b != 0).map(|b| b as char).collect();

    let (phys, bounce) = crate::memory::alloc_dma_contiguous(BOUNCE / 4096).ok_or("no contiguous memory")?;
    let mut args = alloc::vec![10, 0];
    args.extend_from_slice(&[u32::from_le_bytes(*b"buit"), u32::from_le_bytes(*b"en-c"), u32::from_le_bytes(*b"s\0\0\0")]);
    args.resize(18, 0);
    command(CTX_CREATE, &args)?;
    let mut cs = Vec::new();
    shader(&mut cs, H_GEMV, SHADER_COMPUTE, GEMV);
    submit(&cs)?;
    *STATE.lock() = Some(State { phys, bounce, bufs: Vec::new() });
    Ok(renderer)
}
