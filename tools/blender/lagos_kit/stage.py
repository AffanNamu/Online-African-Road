"""Stages the Lagos kit for Unity beside the other kits (transport_kit.stage_unity does the copying): ARO_WORKSPACE=<workspace of the Lagos build> PYTHONPATH=tools/blender python -m lagos_kit.stage --out Assets/ThirdParty/ARO"""
from __future__ import annotations
import argparse, sys
from pathlib import Path
from aro_blender import workspace as ws
from transport_kit.stage_unity import stage
from .specs import IDS


def main() -> int:
    ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); a = ap.parse_args(); staged = stage(ws.default_root(), Path(a.out), IDS, []); print(f"staged {len(staged)} Lagos-kit assets into {a.out}"); return 0 if len(staged) == len(IDS) else 1


if __name__ == "__main__":
    sys.exit(main())
