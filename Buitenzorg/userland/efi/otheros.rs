//! "Another operating system" for the boot manager's test: a tiny UEFI
//! program, put on a GPT disk where Windows keeps its loader
//! (`EFI/Microsoft/Boot/bootmgfw.efi`). When Limine's menu chainloads it, it
//! says so on the serial port and the screen, waits two seconds, and turns
//! the machine off through the firmware.
//!
//! Built by bzimage's build script (rustc --target x86_64-unknown-uefi) into
//! `dist/otheros-gpt.img`; the smoke test `[bootmgr]` boots it.
#![no_std]
#![no_main]

use core::arch::asm;

const TEXT: &str = "OTHER OS BOOTED: chainloaded from Buitenzorg's boot menu\r\n";

fn outb(port: u16, v: u8) {
    unsafe { asm!("out dx, al", in("dx") port, in("al") v, options(nomem, nostack)) }
}

fn inb(port: u16) -> u8 {
    let v: u8;
    unsafe { asm!("in al, dx", in("dx") port, out("al") v, options(nomem, nostack)) }
    v
}

/// COM1, waiting (bounded) for the transmitter.
fn serial(s: &str) {
    for b in s.bytes() {
        for _ in 0..100_000 {
            if inb(0x3FD) & 0x20 != 0 {
                break;
            }
        }
        outb(0x3F8, b);
    }
}

type OutputString = extern "efiapi" fn(this: *mut u8, text: *const u16) -> usize;
type Stall = extern "efiapi" fn(micros: usize) -> usize;
type ResetSystem = extern "efiapi" fn(kind: u32, status: usize, size: usize, data: *const u8) -> !;

/// # Safety
/// Called by the firmware with a valid system table.
#[no_mangle]
pub extern "efiapi" fn efi_main(_image: *mut u8, st: *const u8) -> usize {
    serial(TEXT);
    unsafe {
        // EFI_SYSTEM_TABLE: ConOut at 64, RuntimeServices at 88, BootServices at 96
        let con_out = *(st.add(64) as *const *mut u8);
        if !con_out.is_null() {
            let mut buf = [0u16; 96];
            for (i, c) in TEXT.encode_utf16().take(95).enumerate() {
                buf[i] = c;
            }
            let output: OutputString = *(con_out.add(8) as *const OutputString);
            output(con_out, buf.as_ptr());
        }
        let bs = *(st.add(96) as *const *const u8);
        if !bs.is_null() {
            // EFI_BOOT_SERVICES.Stall at 248
            let stall: Stall = *(bs.add(248) as *const Stall);
            stall(2_000_000);
        }
        let rt = *(st.add(88) as *const *const u8);
        // EFI_RUNTIME_SERVICES.ResetSystem at 104; EfiResetShutdown = 2
        let reset: ResetSystem = *(rt.add(104) as *const ResetSystem);
        reset(2, 0, 0, core::ptr::null());
    }
}

#[panic_handler]
fn panic(_: &core::panic::PanicInfo) -> ! {
    loop {}
}
