"""Keeps the folders of the build machine out of the ELFs that go into the marketplace.

rustc writes the source path of every panic message into the program, and crates from the
registry sit in the home folder, so a package told everybody the user name of its builder.
"""
import os

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))


def hide_build_paths(env):
    """Adds the path remapping to env's RUSTFLAGS. The encoded form is used because a path may hold a space."""
    home = os.path.expanduser("~")
    cargo = env.get("CARGO_HOME") or os.path.join(home, ".cargo")
    # rustc takes the last prefix that matches: the most specific one comes last
    remap = [(home, "home"), (REPO, "buitenzorg-apps"), (cargo, "cargo")]
    flags = env.pop("RUSTFLAGS", "").split() + [f"--remap-path-prefix={a}={b}" for a, b in remap]
    env["CARGO_ENCODED_RUSTFLAGS"] = "\x1f".join(flags)


def check_no_build_paths(elf):
    """Stops the build when the home folder is still in the program, in either slash style."""
    with open(elf, "rb") as f:
        data = f.read().lower()
    home = os.path.join(os.path.expanduser("~"), "").lower()
    for form in {home, home.replace("\\", "/")}:
        at = data.find(form.encode())
        if at >= 0:
            raise SystemExit(f"{elf} holds a path of this computer: {data[at:at + 120].split(bytes(1))[0].decode('latin-1')}")
