# <Document Title>

**English** · [Bahasa Indonesia](<filename>.id.md) · ← Back to [Documentation](../README.md)

> **Metadata**  
> **Doc ID:** `BZ-SPEC-XXX` · **Status:** Draft | Review | Approved · **Architectures:** x86-64, ARM64, RISC-V · **Updated:** YYYY-MM-DD

---

## 1. Purpose & Scope

Briefly state what problem this subsystem, feature, or release solves and what is explicitly out of scope.

---

## 2. User Experience & Interface

Describe the visible behavior, keyboard shortcuts, CLI commands, and error handling in plain active voice.

| Action / Command | Behavior | Notes |
|---|---|---|
| `<command>` | What it does immediately | Constraints or flags |

---

## 3. Architecture & Data Flow

Summarize the kernel / userland boundary, files touched, and invariants.

```text
[Userland App] ──► [Syscall / VFS] ──► [Kernel Subsystem] ──► [Device / Disk]
```

---

## 4. Verification & Self-Tests

List exact commands and expected milestones before merging:

```powershell
# Host / build check
dotnet test ...
# On-device verification
# Expect: MILESTONE: <SUBSYSTEM> OK
```

---

*Buitenzorg OS · Gravicode Studios*
