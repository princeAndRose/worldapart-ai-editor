"""Locate the thumbnail archive inside our freshly built WPF companion.

Game resource discovery happens at runtime. No game offsets or build IDs are
part of the Workshop package.
"""
import argparse
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--classic', type=Path, required=True)
args = parser.parse_args()
classic = args.classic.read_bytes()
archive = (root.parent / 'portraits.zip').read_bytes()
offset = classic.find(archive)
if offset < 0 or classic.find((root.parent / 'catalog.json').read_bytes()) < 0:
    raise ValueError('Build both editors with the same catalog and thumbnails')
index = dict(classicHash=hashlib.sha256(classic).hexdigest(), portraitOffset=offset, portraitLength=len(archive))
target = root / 'vendor/workshop-index.json'
target.parent.mkdir(exist_ok=True)
target.write_text(json.dumps(index, separators=(',', ':')), encoding='utf-8')
print('Workshop thumbnail index:', target.stat().st_size, 'bytes')
