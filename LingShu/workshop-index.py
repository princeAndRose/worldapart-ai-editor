"""Generate a seek index for the installed game's dialogue images and greetings.

Only bundle identifiers, block lengths, rectangles, offsets and hashes enter the
public build. The classic editor already published for this game version holds
the original catalog and small portraits. Never read player profiles or saves.
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path

import lz4.block
import UnityPy

root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--classic', type=Path, required=True)
parser.add_argument('--game', type=Path, default=root.parents[1])
args = parser.parse_args()
package = args.game / 'WorldApart_Data/StreamingAssets/yoo/DefaultPackage'
manifest = json.loads((package / 'DefaultPackage_1.0.json').read_text('utf-8-sig'))
files = {a['AssetPath'].lower(): manifest['BundleList'][a['BundleID']]['FileHash']
         for a in manifest['AssetList']}
sha = lambda data: hashlib.sha256(data).hexdigest()


def check(ok, description):
    if not ok:
        raise ValueError(description)


def read_bundle(asset):
    name = files[asset]
    raw = (package / (name + '.bundle')).read_bytes()
    start = 24 if raw.startswith(b'A1BNDLHP') else 0
    check(raw[start:start+12] == b'UnityFS\0\0\0\0\x08', 'Unexpected bundle format')
    pos = raw.index(b'\0', raw.index(b'\0', start+12)+1)+1
    size, packed, plain, flags = struct.unpack_from('>QIII', raw, pos)
    check(flags == 0x243 and size == len(raw)-start, 'Unexpected compression flags')
    head = start + ((pos+20-start+15)//16)*16
    offset = start + ((head+packed-start+15)//16)*16
    data = lz4.block.decompress(raw[head:head+packed], uncompressed_size=plain)
    count = struct.unpack_from('>I', data, 16)[0]
    blocks = [struct.unpack_from('>IIH', data, 20+i*10) for i in range(count)]
    check(all(f == 3 and n == 131072 for n, _, f in blocks[:-1]) and blocks[-1][2] == 3, 'Block layout')
    check(offset + sum(b[1] for b in blocks) == len(raw), 'Unexpected bundle length')
    ptr = 20 + 10*count
    nodes = {}
    node_count = struct.unpack_from('>I', data, ptr)[0]
    ptr += 4
    for _ in range(node_count):
        node, length, _ = struct.unpack_from('>QQI', data, ptr)
        end = data.index(b'\0', ptr+20)
        nodes[data[ptr+20:end].decode()] = (node, length)
        ptr = end + 1
    spec = dict(file=name+'.bundle', offset=offset, sizes=[b[1] for b in blocks],
                lastSize=blocks[-1][0], length=len(raw), digest=sha(raw))
    return UnityPy.load(raw[start:]), nodes, spec


classic = args.classic.read_bytes()
archive = (root.parent / 'portraits.zip').read_bytes()
check(sha(classic) == '029f1b78fc3bf307bf10463a4d858bed11ed240a45bedec1e268bf0915a9dfc2',
      'Use the public v0.4.7 release for the classic companion')
check(classic.find(archive) >= 0 and classic.find((root.parent / 'catalog.json').read_bytes()) >= 0,
      'The classic release and local catalog must match')
index = dict(classicHash=sha(classic), portraitOffset=classic.find(archive), portraitLength=len(archive))
del classic, archive
library = json.loads((root / 'light/library.json').read_text('utf-8'))
wanted = set(library['figures'].values())
bundle, nodes, index['images'] = read_bundle('assets/res/gui/atlas/avg/100000_idle.png')
rects = {}
for obj in bundle.objects:
    if obj.type.name != 'Sprite':
        continue
    sprite = obj.read()
    name = sprite.m_Name + '.png'
    if name not in wanted:
        continue
    tex = sprite.m_RD.texture.read()
    stream = tex.m_StreamData
    check((tex.m_TextureFormat, tex.m_Width, tex.m_Height, stream.size) == (12, 1920, 1080, 2073600)
          and tex.m_Name == sprite.m_Name and not (sprite.m_RD.settingsRaw & 1), name)
    start, length = nodes[Path(stream.path).name]
    check(stream.offset+stream.size <= length, 'Truncated texture')
    r = sprite.m_RD.textureRect
    rects[name] = [start + stream.offset, round(r.x), round(r.y), round(r.x+r.width), round(r.y+r.height)]
check(set(rects) == wanted and len(wanted) == 356, 'Incomplete figure index')
index.update(rects=rects, figures=library['figures'])
del bundle

table = 'assets/luban/data/tbnpcbasecfg.json'
bundle, nodes, index['table'] = read_bundle(table)
text = next(obj for path, obj in bundle.container.items() if path.lower() == table).read()
script = text.m_Script if isinstance(text.m_Script, bytes) else text.m_Script.encode('utf-8')
reader = text.object_reader
start = reader.get_raw_data().index(script)
check(list(nodes.values())[0][0] == 0, 'Unexpected table layout')
index.update(scriptOffset=reader.byte_start + start, scriptLength=len(script))
target = root / 'vendor/workshop-index.json'
target.parent.mkdir(exist_ok=True)
target.write_text(json.dumps(index, separators=(',', ':')), encoding='utf-8')
print('Workshop metadata:', len(rects), 'figures, index size', target.stat().st_size)
