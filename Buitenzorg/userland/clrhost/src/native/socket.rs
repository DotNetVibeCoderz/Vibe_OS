//! `<sys/socket.h>`. Native libraries have no network here: managed code has
//! (`System.Net` over the kernel's TCP), and a library whose network fails
//! falls back on it or says so.

use alloc::string::ToString;
use core::ffi::{c_char, c_int};

use super::libc::{failed, functions, string, Function};

const AF_INET: c_int = 2;
const AF_INET6: c_int = 10;

extern "C" fn no_socket() -> isize {
    const EAFNOSUPPORT: c_int = 97;
    failed(EAFNOSUPPORT)
}
extern "C" fn no_name() -> c_int {
    const EAI_FAIL: c_int = -4;
    EAI_FAIL
}
extern "C" fn nothing() {}
extern "C" fn gai_strerror(_code: c_int) -> *const c_char {
    c"Native libraries have no network on Buitenzorg".as_ptr()
}
extern "C" fn swap16(n: u16) -> u16 {
    n.swap_bytes()
}
extern "C" fn swap32(n: u32) -> u32 {
    n.swap_bytes()
}

unsafe extern "C" fn inet_pton(family: c_int, text: *const c_char, to: *mut u8) -> c_int {
    let text = string(text);
    let bytes = match family {
        AF_INET => text.parse::<core::net::Ipv4Addr>().map(|a| a.octets().to_vec()).ok(),
        AF_INET6 => text.parse::<core::net::Ipv6Addr>().map(|a| a.octets().to_vec()).ok(),
        _ => return no_socket() as c_int,
    };
    let Some(bytes) = bytes else { return 0 };
    core::ptr::copy_nonoverlapping(bytes.as_ptr(), to, bytes.len());
    1
}
unsafe extern "C" fn inet_ntop(family: c_int, from: *const u8, to: *mut u8, room: u32) -> *const u8 {
    let text = match family {
        AF_INET => core::net::Ipv4Addr::from(*(from as *const [u8; 4])).to_string(),
        AF_INET6 => core::net::Ipv6Addr::from(*(from as *const [u8; 16])).to_string(),
        _ => {
            no_socket();
            return core::ptr::null();
        }
    };
    if text.len() >= room as usize {
        failed::<c_int>(28);
        return core::ptr::null();
    }
    core::ptr::copy_nonoverlapping(text.as_ptr(), to, text.len());
    *to.add(text.len()) = 0;
    to
}

pub static FUNCTIONS: &[Function] = functions![
    "socket" => no_socket, "socketpair" => no_socket, "connect" => no_socket, "bind" => no_socket, "listen" => no_socket, "accept" => no_socket,
    "accept4" => no_socket, "send" => no_socket, "sendto" => no_socket, "sendmsg" => no_socket, "recv" => no_socket, "recvfrom" => no_socket,
    "recvmsg" => no_socket, "shutdown" => no_socket, "getsockopt" => no_socket, "setsockopt" => no_socket, "getsockname" => no_socket,
    "getpeername" => no_socket, "getaddrinfo" => no_name, "getnameinfo" => no_name, "freeaddrinfo" => nothing, gai_strerror, inet_pton, inet_ntop,
    "htons" => swap16, "ntohs" => swap16, "htonl" => swap32, "ntohl" => swap32,
];
