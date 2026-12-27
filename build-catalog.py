"""Build a base-table directory, exposing only fields present in game tables."""
import argparse, json
from pathlib import Path
root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--tables', type=Path, required=True)
parser.add_argument('--version', default='', help='Optional reference label for this snapshot')
parser.add_argument('--game', type=Path, default=root.parent)
args = parser.parse_args()
def read(name):
    return json.loads((args.tables / (name+'.json')).read_text('utf-8-sig'))
base_rows = read('tbnpcbasecfg')
base = {r['id']: r for r in base_rows}
personas = read('tbnpcaipersona')
prompts = read('tbaiprompttemplate')
if not base or len(base) != len(base_rows) or not personas or not prompts or len({p['npcId'] for p in personas}) != len(personas):
    raise ValueError('Empty or duplicate reference data')
persona_by_id = {p['npcId']: p for p in personas}
if set(persona_by_id) - set(base):
    raise ValueError('Persona references an unknown base ID')
catalog = {'Version': args.version, 'Npcs': [], 'Prompts': []}
for npc_id, b in base.items():
    # Non-positive IDs are placeholder records, not editable character identities.
    if npc_id <= 0:
        continue
    p = persona_by_id.get(npc_id)
    fields = {k:p[k] for k in ('hiddenPersona','hiddenTrigger','overDrive')} if p else {}
    fields['propPlot'] = b.get('propPlot',{})
    if p:
        fields['usePersonalIntimacyAttitude'] = {'value':str(p['usePersonalIntimacyAttitude']).lower()}
        for field in ('attitudeByIntimacy','daoCompanionAttitudeByIntimacy'):
            for tier, text in p[field]: fields[field+':'+str(tier)] = text
    catalog['Npcs'].append({'Id':npc_id, 'Name':b.get('npcName',{}).get('zh-Hans','未命名配置'), 'Title':b.get('npcTitle',{}).get('zh-Hans',''), 'Style':p['speakStyle'] if p else {}, 'Portrait':b.get('portraitIcon','').lower(), 'Fields':fields, 'BackgroundOnly':p is None, 'SearchNames':' / '.join(dict.fromkeys(b.get('npcName',{}).values()))})
catalog['Prompts'] = [{'Key':r['templateKey'], 'Text':r['templateText']} for r in prompts]
out = root/'catalog.json'
out.write_text(json.dumps(catalog, ensure_ascii=False, separators=(',',':')), 'utf-8')
print(f'{len(catalog["Npcs"])} NPC configurations; {len(catalog["Prompts"])} templates; game {args.version}')
