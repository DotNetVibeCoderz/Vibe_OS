#!/usr/bin/env python3
"""Cross-builds StencilCraft for Buitenzorg OS: STENCILCRAFT.ELF beside the app.manifest."""
import os, sys

APP_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(APP_DIR, "..", "..", "Common", "craft-bz-app", "scripts"))
from craft_build import build

build(APP_DIR, "StencilCraft")
