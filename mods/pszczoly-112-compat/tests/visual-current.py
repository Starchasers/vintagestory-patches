#!/usr/bin/env python3
"""Exact archive evidence + real-SDK VisualRepair regression runner (no game launch).
Requires Python json5 and .NET 10. Arguments: pack.zip client.tar.gz SDK dotnet.
Build/output/fixture files go under TMPDIR, not into sibling-owned project files.
"""
import base64, collections, hashlib, io, json, os, pathlib, struct, subprocess, sys, tarfile, zipfile
import json5
HERE = pathlib.Path(__file__).resolve().parent
pack, client, sdk, dotnet = map(pathlib.Path, sys.argv[1:])
work = pathlib.Path(os.environ['TMPDIR']) / 'visual-current-test'
work.mkdir(exist_ok=True)
assets = {}
provenance = {}
need = {
 'heraldrybanners:itemtypes/banner.json', 'capes:itemtypes/cape.json',
 'heraldry:blocktypes/heraldryworkbench.json',
 'heraldry:shapes/block/heraldryworkbench.json',
 'heraldrybanners:shapes/item/banner-normal.json', 'heraldrybanners:shapes/item/banner-detailed.json',
 'capes:shapes/item/cape-normal.json',
 'heraldrybanners:shapes/block/pole/banner-ground1x3.json',
 'heraldrybanners:shapes/block/pole/banner-wall2.json', 'heraldrybanners:shapes/block/pole/flag-ground1x4.json',
 'saucealot:shapes/item/food/meat/red.json', 'saucealot:shapes/item/food/meat/primemeat.json',
 'saucealot:shapes/item/food/meat/bushmeat-nugget.json', 'saucealot:itemtypes/food/saucedmeat.json',
 'equusdestrier:shapes/entity/destrier/horsejuvenile.json', 'fromgoldencombs:lang/en.json',
 'fromgoldencombs:blocktypes/ceramicpot/hivetop-new.json', 'coreofart:patches/claypot.json',
 'chiseltools:blocktypes/tiles.json', 'combatoverhaul:patches/weapons/club.json',
 'combatoverhaul:jsonpatches/ruined-weapons.json', 'game:patches/trough-large.json',
 'temporalsymphony:patches/shapes/thunderlord.json', 'temporalsymphony:patches/thunderlord/animations.json',
 'game:itemtypes/combatoverhaul/club.json',
}
texture_targets = {
 'game:textures/block/cloth/linen/blue.png', 'game:textures/block/wood/planks/oak1.png',
 'game:textures/block/wood/debarked/oak.png', 'game:textures/block/wood/bark/aged.png', 'butchering:textures/item/food/rawprimemeat.png',
 'saucealot:textures/item/food/bbqmeat/raw.png',
 'expandedfoods:textures/item/food/grain/breading/flax-raw.png',
 'equusdestrier:textures/entity/destrier/destrier-dapplegrey.png',
}
def add(key, data, source):
    assets[key] = data
    provenance[key] = {'source': source, 'sha256': hashlib.sha256(data).hexdigest(), 'bytes': len(data)}
all_names = set()
with zipfile.ZipFile(pack) as outer:
    for mod in outer.namelist():
        if not mod.endswith('.zip'): continue
        with zipfile.ZipFile(io.BytesIO(outer.read(mod))) as z:
            for name in z.namelist():
                parts = name.split('/')
                if len(parts)<4 or parts[0]!='assets' or name.endswith('/'): continue
                key = parts[1]+':'+('/'.join(parts[2:]))
                all_names.add(key)
                if key in need or key in texture_targets: add(key,z.read(name),mod+'!'+name)
missing = need-assets.keys()
assert not missing, missing
client_names = set()
client_dims = {}
client_md5 = hashlib.md5(client.read_bytes()).hexdigest()
assert client_md5 == 'ecfa56411b0a2912ebba29839fa98a3f', client_md5
with tarfile.open(client) as t:
    for member in t:
        if not member.isfile() or '/assets/' not in member.name: continue
        path = member.name.split('/assets/',1)[1]
        if '/' not in path: continue
        domain, path = path.split('/',1)
        key = 'game:'+path if domain in ('survival','creative','game') else domain+':'+path
        client_names.add(key)
        if key in texture_targets or (path.startswith('textures/block/wood/trough/') and path.endswith('.png')):
            stream=t.extractfile(member)
            assert stream is not None
            data=stream.read()
            if key in texture_targets: add(key,data,member.name)
            if '/trough/' in path: client_dims[key]=list(struct.unpack('>II',data[16:24]))
        if key == 'game:itemtypes/tool/club.json':
            stream=t.extractfile(member)
            assert stream is not None
            add(key,stream.read(),member.name)
all_names |= client_names
assert texture_targets <= assets.keys(), texture_targets-assets.keys()
club=json5.loads(assets['game:itemtypes/tool/club.json'].decode())
original_club=json.loads(json.dumps(club))
for patch in json.loads(assets['combatoverhaul:patches/weapons/club.json']):
    del club['allowedVariants'][int(patch['path'].rsplit('/',1)[1])]
after_native=list(club['allowedVariants'])
club['allowedVariants']=[x for x in club['allowedVariants'] if not x.endswith('-ruined')]
assert club['variantgroups']==original_club['variantgroups'] and not club['allowedVariants']
# This is a replay of the exact club-affecting patch operations, NOT a full native mod launch.
add('game:itemtypes/tool/club.json',json.dumps(club).encode(),'club-affecting-patch-replay')
a=json.loads(assets['temporalsymphony:patches/thunderlord/animations.json'])
b=json.loads(assets['temporalsymphony:patches/shapes/thunderlord.json'])
base=next(p['value'] for p in b if p['path']=='/animations')
conflicts={}
for patch in a:
    value=patch.get('value',{})
    if not isinstance(value,dict) or value.get('code') not in ('roar','idle'): continue
    other=next(x for x in base if x['code']==value['code'])
    assert value != other, 'Re-evaluate blocker: exact-content equality changed'
    conflicts[value['code']]={'identical':False,'append_sha256':hashlib.sha256(json.dumps(value,sort_keys=True).encode()).hexdigest(),'replacement_sha256':hashlib.sha256(json.dumps(other,sort_keys=True).encode()).hexdigest(),'differing_fields':[k for k in set(value)|set(other) if value.get(k)!=other.get(k)]}
assert set(conflicts)=={'roar','idle'}
assert 'game:textures/item/resource/ungraded/alum.png' not in all_names
assert 'artofcooking:textures/block/liquid/compote.png' not in all_names
assert not any('textures/' in k and 'compote' in k for k in all_names)
assert 'game:textures/block/clay/earthyorangeclay.png' not in all_names
assert 'chiseltools:shapes/block/basic/tiles.json' not in all_names
assert client_dims['game:textures/block/wood/trough/large/shadow.png']==[32,32]
assert client_dims['game:textures/block/wood/trough/small/peanut.png']==[32,16]
# Unsupported unrelated historical mods never become repair targets.
src=(HERE.parent/'src/VisualRepair.cs').read_text()
assert all(x not in src.lower() for x in ['swordz','exoticgoods','tradeomat'])
evidence={'pack_sha256':hashlib.sha256(pack.read_bytes()).hexdigest(),'client_url':'https://cdn.vintagestory.at/gamefiles/stable/vs_client_linux-x64_1.22.7.tar.gz','client_md5':client_md5,'selected_assets':provenance,'club_patch_replay':{'native_remaining':after_native,'final_allowedVariants':club['allowedVariants'],'variantgroups_preserved':True},'thunderlord_conflicts':conflicts,'trough_dimensions':client_dims,'assertions':'Missing legacy alum, compote, earthy clay, and ChiselTools shape checked against all archive filenames.'}
(HERE/'visual-current-evidence.json').write_text(json.dumps(evidence,indent=2,sort_keys=True)+'\n')
fixture=work/'assets.json'
fixture.write_text(json.dumps({k:base64.b64encode(v).decode() for k,v in assets.items()}))
subprocess.run([str(dotnet),'run','--project',str(HERE/'visual-current.csproj'),f'-p:GameDir={sdk.resolve()}','--',str(fixture),str(sdk)],check=True)
print('PASS exact-pack/client filename, dimensions, club-patch replay and conflicting animation evidence')
