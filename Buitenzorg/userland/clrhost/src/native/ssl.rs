//! What native code finds when it asks for OpenSSL.
//!
//! libgit2 as LibGit2Sharp ships it for Linux takes its SHA-256 from whatever
//! OpenSSL the system has, and calls a null pointer when there is none. So
//! these three functions are there. Anything else, TLS above all, is not:
//! managed code has that (`System.Net.Security`), and who looks a function up
//! gets the plain answer.

use core::ffi::c_int;

use sha2::digest::generic_array::GenericArray;

/// `SHA256_CTX`.
#[repr(C)]
struct Sha256 {
    state: [u32; 8],
    /// Bits so far, low half first.
    bits: [u32; 2],
    block: [u8; 64],
    /// How much of the block is filled, and how long the result is.
    filled: u32,
    size: u32,
}

const START: [u32; 8] = [0x6a09_e667, 0xbb67_ae85, 0x3c6e_f372, 0xa54f_f53a, 0x510e_527f, 0x9b05_688c, 0x1f83_d9ab, 0x5be0_cd19];

unsafe extern "C" fn sha256_init(c: *mut Sha256) -> c_int {
    c.write(Sha256 { state: START, bits: [0; 2], block: [0; 64], filled: 0, size: 32 });
    1
}

impl Sha256 {
    fn add(&mut self, mut data: &[u8]) {
        let bits = (self.bits[0] as u64 | (self.bits[1] as u64) << 32).wrapping_add(data.len() as u64 * 8);
        self.bits = [bits as u32, (bits >> 32) as u32];
        while !data.is_empty() {
            let filled = self.filled as usize % 64;
            if filled == 0 && data.len() >= 64 {
                let whole = data.len() / 64 * 64;
                for block in data[..whole].chunks_exact(64) {
                    sha2::compress256(&mut self.state, &[*GenericArray::from_slice(block)]);
                }
                data = &data[whole..];
                continue;
            }
            let n = data.len().min(64 - filled);
            self.block[filled..filled + n].copy_from_slice(&data[..n]);
            self.filled = (filled + n) as u32 % 64;
            if filled + n == 64 {
                sha2::compress256(&mut self.state, &[*GenericArray::from_slice(&self.block)]);
            }
            data = &data[n..];
        }
    }
}

unsafe extern "C" fn sha256_update(c: *mut Sha256, data: *const u8, bytes: usize) -> c_int {
    if bytes > 0 {
        (*c).add(core::slice::from_raw_parts(data, bytes));
    }
    1
}

unsafe extern "C" fn sha256_final(to: *mut u8, c: *mut Sha256) -> c_int {
    let c = &mut *c;
    let bits = c.bits[0] as u64 | (c.bits[1] as u64) << 32;
    c.add(&[0x80]);
    while c.filled % 64 != 56 {
        c.add(&[0]);
    }
    c.add(&bits.to_be_bytes());
    for (n, word) in c.state.iter().enumerate() {
        core::ptr::copy_nonoverlapping(word.to_be_bytes().as_ptr(), to.add(4 * n), 4);
    }
    1
}

/// Whether the library called `name` is OpenSSL.
pub fn is(name: &str) -> bool {
    matches!(name.split(".so").next(), Some("libssl" | "libcrypto"))
}

pub fn find(name: &str) -> usize {
    match name {
        "SHA256_Init" => sha256_init as *const () as usize,
        "SHA256_Update" => sha256_update as *const () as usize,
        "SHA256_Final" => sha256_final as *const () as usize,
        _ => 0,
    }
}
