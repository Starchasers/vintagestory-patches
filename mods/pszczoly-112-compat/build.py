#!/usr/bin/env python3
"""Deterministic installable package; never bundles game/provider assemblies."""
import argparse, hashlib, json, os, pathlib, shutil, subprocess, zipfile
ROOT = pathlib.Path(__file__).resolve().parent
p = argparse.ArgumentParser()
p.add_argument('--game-dir', required=True, type=pathlib.Path)
p.add_argument('--dotnet', default='dotnet')
p.add_argument('--scratch', required=True, type=pathlib.Path)
p.add_argument('--output', type=pathlib.Path)
a = p.parse_args()
for file in ('VintagestoryAPI.dll', 'Lib/Newtonsoft.Json.dll'):
    if not (a.game_dir / file).is_file(): p.error(f'Missing exact SDK file: {file}')
a.scratch.mkdir(parents=True, exist_ok=True)
subprocess.run([a.dotnet, 'build', str(ROOT/'Pszczoly112Compat.csproj'), '-c', 'Release', '--artifacts-path', str(a.scratch/'build'), f'-p:GameDir={a.game_dir.resolve()}'], check=True)
meta = json.loads((ROOT/'modinfo.json').read_text())
assemblies = list((a.scratch/'build/bin/Pszczoly112Compat').rglob('Pszczoly112Compat.dll'))
assert len(assemblies) == 1, assemblies
output = a.output or ROOT/'dist'/f'pszczoly112compat_{meta["version"]}.zip'
output.parent.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(output, 'w', compression=zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for name, data in sorted({'modinfo.json':(ROOT/'modinfo.json').read_bytes(), 'Pszczoly112Compat.dll':assemblies[0].read_bytes()}.items()):
        info=zipfile.ZipInfo(name, date_time=(2020,1,1,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED;info.create_system=3;info.external_attr=0o100644<<16
        z.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
with zipfile.ZipFile(output) as z:
    assert z.testzip() is None
    assert sorted(z.namelist()) == ['Pszczoly112Compat.dll', 'modinfo.json']
print(json.dumps({'zip':str(output), 'sha256':hashlib.sha256(output.read_bytes()).hexdigest(), 'bytes':output.stat().st_size}, indent=2))
