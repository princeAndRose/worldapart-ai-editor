"""Read the local game's NPC table, dialogue sprites and existing editor thumbnails.

Only assets referenced by the local catalog are bundled. No savegames are opened.
"""
import hashlib
import json
from pathlib import Path
import re
from zipfile import ZipFile

root = Path(__file__).resolve().parent
editor = root.parent
game = editor.parent / 'WorldApart_Data'
out = root / 'light'
package = game / 'StreamingAssets/yoo/DefaultPackage'
manifest = json.loads((package / 'DefaultPackage_1.0.json').read_text('utf-8-sig'))
catalog = json.loads((editor / 'catalog.json').read_text('utf-8-sig'))
metadata = game / 'il2cpp_data/Metadata/global-metadata.dat'
if hashlib.sha256(metadata.read_bytes()).hexdigest() != catalog['MetadataHash']:
    raise RuntimeError('Refresh catalog.json and portraits.zip for this installation first.')

featured = (100000, 190012, 190102, 110031)
index_file = out / 'library.json'
assets = {a['AssetPath'].lower():a['BundleID'] for a in manifest['AssetList']}
table = 'assets/luban/data/tbnpcbasecfg.json'
stamp = hashlib.sha256()
for f in (Path(__file__), editor/'catalog.json', editor/'portraits.zip', package/'DefaultPackage_1.0.json'):
    stamp.update(f.read_bytes())
stamp = stamp.hexdigest()
if index_file.exists():
    cached = json.loads(index_file.read_text('utf-8'))
    if (cached['stamp']==stamp and (out/'portraits/index.json').exists()
        and all((out / 'figures' / v).is_file() for v in cached['figures'].values())
        and all((out / 'portraits' / v).is_file() for v in cached['avatars'].values())):
        print('Local game artwork ready:',len(cached['figures']))
        raise SystemExit(0)

import UnityPy

def bundle(num):
    name = manifest['BundleList'][num]['FileHash']
    data = (package / (name+'.bundle')).read_bytes()
    return UnityPy.load(data[24:] if data.startswith(b'A1BNDLHP') else data)

def greeting_table():
    pack = bundle(assets[table])
    asset = next(obj for name,obj in pack.container.items() if name.lower()==table)
    source = asset.read().m_Script
    source = source.decode('utf-8-sig') if isinstance(source,bytes) else source
    return {row['id']:row.get('greetings') or [] for row in json.loads(source)}

(out / 'figures').mkdir(exist_ok=True, parents=True)
(out / 'portraits').mkdir(exist_ok=True, parents=True)
with ZipFile(editor/'portraits.zip') as portrait_zip:
    avatars = json.loads(portrait_zip.read('index.json'))
    for file in set(avatars.values()) | {'index.json'}:
        if file!='index.json' and not re.fullmatch(r'\d+\.png',file):
            raise ValueError('Unexpected portrait filename')
        (out/'portraits'/file).write_bytes(portrait_zip.read(file))

groups = {}
for icon,thumb in avatars.items():
    key = 'assets/res/gui/atlas/avg/'+Path(icon).stem+'_idle.png'
    if key in assets:
        groups.setdefault(assets[key],{})[key] = thumb
figures = {}
for group,keys in groups.items():
    pack = bundle(group)
    for path,obj in pack.container.items():
        key=path.lower()
        if key not in keys or obj.type.name!='Sprite':
            continue
        name = Path(key).name
        # Preserve the complete original sprite, including its transparent margins.
        obj.read().image.save(out/'figures'/name,format='PNG')
        figures[keys[key]]=name

greetings = greeting_table()
npcs = {n['Id']: n for n in catalog['Npcs']}
intro = {idx:lines[0] for idx,lines in greetings.items() if lines and idx in npcs}
people = []
for idx in featured:
    n = npcs[idx]
    thumb=avatars[n['Portrait']]
    if thumb not in figures:
        raise ValueError('Missing featured artwork for '+str(idx))
    people.append(dict(npc=idx,name=n['Name'],title=n['Title'],portrait='./portraits/'+thumb,
                       background=n['Fields']['propPlot']['zh-Hans'],style=n['Style']['zh-Hans'],
                       greeting=intro.get(idx,{}).get('zh-Hans','')))

index_file.write_text(json.dumps(dict(stamp=stamp,figures=figures,avatars=avatars,people=people,
                                      intros=intro),ensure_ascii=False,separators=(',',':')),encoding='utf-8')
print('NPCs', len(npcs), 'original dialogue sprites',len(figures),'thumbnails',len(avatars))
