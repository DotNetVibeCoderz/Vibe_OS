# PerambanServo Package (`perambanservo.bzpkg`)

- **Package ID:** `org.buitenzorg.perambanservo`
- **Version:** `1.0.1`
- **Origin:** Flagship Port for Buitenzorg OS (Servo `stylo 0.26` + `html5ever 0.40` + `taffy 0.17` + `parley 0.14` + `vello_cpu 0.5` + `usvg 0.51` + `boa_engine 0.20` + `rustls` TLS 1.3)
- **Category:** `INTERNET`
- **Architecture:** Native Static Non-PIE ELF (`x86_64` linked to Buitenzorg OS POSIX `musl` + `libbz.a`; `aarch64` build automated via GitHub Actions CI)
- **Package Size:** `14,778,868` bytes (`14.09 MiB`)
- **SHA-256:** `8886636e39cbf4b747c8887dbf55f1c8b9a5d720184f22eebb84c11646c803fc`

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
