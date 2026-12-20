//! VNC authentication: DES of the 16-byte challenge, keyed by the password's
//! first 8 bytes with each byte's bits reversed (the RFB quirk).

use des::cipher::{BlockEncrypt, KeyInit};

/// The response a viewer that knows `password` gives to `challenge`.
pub fn response(password: &str, challenge: &[u8; 16]) -> [u8; 16] {
    let mut key = [0u8; 8];
    for (i, b) in password.bytes().take(8).enumerate() {
        key[i] = b.reverse_bits();
    }
    encrypt(&key, challenge)
}

fn encrypt(key: &[u8; 8], data: &[u8; 16]) -> [u8; 16] {
    let cipher = des::Des::new_from_slice(key).expect("8-byte key");
    let mut out = *data;
    for block in out.chunks_mut(8) {
        cipher.encrypt_block(des::cipher::generic_array::GenericArray::from_mut_slice(block));
    }
    out
}

/// The FIPS 46 example: key 133457799BBCDFF1, 0123456789ABCDEF -> 85E813540F0AB405.
pub fn self_test() -> bool {
    let key = [0x13, 0x34, 0x57, 0x79, 0x9B, 0xBC, 0xDF, 0xF1];
    let mut data = [0u8; 16];
    data[..8].copy_from_slice(&[0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF]);
    data[8..].copy_from_slice(&[0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF]);
    let out = encrypt(&key, &data);
    out[..8] == [0x85, 0xE8, 0x13, 0x54, 0x0F, 0x0A, 0xB4, 0x05] && out[..8] == out[8..]
}
