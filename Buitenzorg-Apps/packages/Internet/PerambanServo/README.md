# PerambanServo Package (`perambanservo.bzpkg`)

- **Package ID:** `org.buitenzorg.perambanservo`
- **Version:** `1.0.0`
- **Origin:** Flagship Port for Buitenzorg OS (Servo `stylo 0.26` + `html5ever 0.40` + `taffy 0.17` + `parley 0.14` + `vello_cpu 0.5` + `usvg 0.51` + `boa_engine 0.20` + `rustls` TLS 1.3)
- **Category:** `INTERNET`
- **Architecture:** Native Static Non-PIE ELF (`x86_64` linked to Buitenzorg OS POSIX `musl` + `libbz.a`; `aarch64` build automated via GitHub Actions CI)
- **Package Size:** `14,792,404` bytes (`14.11 MiB`)
- **SHA-256:** `f7b0d4da67661f6033eca30eb05f53932e30215d9f4cfec2b64b77d360121e84`

## Install on Buitenzorg OS

```bash
bz install perambanservo
run perambanservo
```

## Source, Cross-Build & Documentation

- Source: [src/Internet/PerambanServo](../../../src/Internet/PerambanServo/README.md)
- Cross-build script: [build-buitenzorg.py](../../../src/Internet/PerambanServo/scripts/build-buitenzorg.py)
- GitHub Actions CI: [peramban-servo.yml](../../../../.github/workflows/peramban-servo.yml)
- Checksum file: [perambanservo.bzpkg.sha256](perambanservo.bzpkg.sha256)
