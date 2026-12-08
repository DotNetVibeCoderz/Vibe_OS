#!/usr/bin/env bash
# Buitenzorg Mikro (Sulur S6): the MCU watch profile. Builds the .NET watch
# app (userland/mikro/app) and the Cortex-M firmware that runs it with RustCLR
# (userland/mikro -> target/thumbv7em-none-eabihf/release/bzmikro).
# Needs the .NET SDK and the nightly thumbv7em-none-eabihf target
# (rust-toolchain.toml in userland/mikro asks rustup for it).
# Run it: qemu-system-arm -M mps2-an386 -nographic -semihosting -kernel <bzmikro>
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root/userland/mikro/app"
dotnet build -c Release -nologo -v q
cd "$root/userland/mikro"
cargo build --release
echo "mikro: $root/userland/mikro/target/thumbv7em-none-eabihf/release/bzmikro"
