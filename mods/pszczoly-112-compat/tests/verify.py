#!/usr/bin/env python3
"""Exercise real 1.22.7 Asset/compatibility/native JSON patch loaders, without a world."""
import argparse, io, json, os, pathlib, re, subprocess, zipfile
HERE=pathlib.Path(__file__).resolve().parent
p=argparse.ArgumentParser();p.add_argument('--pack',required=True,type=pathlib.Path);p.add_argument('--game-dir',required=True,type=pathlib.Path);p.add_argument('--dotnet',default='dotnet');p.add_argument('--scratch',required=True,type=pathlib.Path);p.add_argument('--baseline',action='store_true');a=p.parse_args();a.scratch.mkdir(parents=True,exist_ok=True)
assets={};modids=['game','survival','creative']
for base in ('game','survival','creative'):
    for path in (a.game_dir/'assets'/base).rglob('*.json'):assets['game:'+path.relative_to(a.game_dir/'assets'/base).as_posix()]=path.read_text(encoding='utf-8-sig')
with zipfile.ZipFile(a.pack) as pack:
    for name in pack.namelist():
        if not name.startswith('mods/') or not name.endswith('.zip'):continue
        with zipfile.ZipFile(io.BytesIO(pack.read(name))) as mod:
            match=re.search(r'"modid"\s*:\s*"([^"]+)"',mod.read('modinfo.json').decode('utf-8-sig'),re.I)
            if match is None:raise ValueError('Missing modid in '+name)
            modids.append(match[1].lower())
            for name in mod.namelist():
                parts=name.split('/')
                if len(parts)>3 and parts[0]=='assets' and name.endswith('.json'):assets[parts[1]+':'+('/'.join(parts[2:]))]=mod.read(name).decode('utf-8-sig')
                if name.endswith('jsonpatcheslib.dll'):(a.scratch/'jsonpatcheslib.dll').write_bytes(mod.read(name))
fixture=a.scratch/'composition-fixture.json';fixture.write_text(json.dumps({'assets':assets,'modids':modids}))
contracts=a.scratch/'contracts-fixture.json';contracts.write_text(json.dumps(assets))
results=[]
for project,side in [('contracts',''),('composition','Server'),('composition','Client')]:
    report=HERE/f'{project}-{side or "unit"}-{"red" if a.baseline else "green"}.json'
    params=[str(contracts),str(a.game_dir),str(a.scratch)] if project=='contracts' else [str(fixture),str(a.game_dir),str(a.scratch),str(report)]
    if a.baseline:params.append('--baseline')
    if side=='Client':params.append('--client')
    cmd=[a.dotnet,'run','--project',str(HERE/f'{project}.csproj'),f'-p:GameDir={a.game_dir}',f'-p:ProbeDir={a.scratch}','--',*params]
    result=subprocess.run(cmd,text=True,capture_output=True);print(result.stdout,end='');print(result.stderr,end='');results.append(result.returncode)
    if project=='contracts':report.write_text(json.dumps({'baseline':a.baseline,'exit_code':result.returncode,'stdout':result.stdout,'stderr':result.stderr},indent=2))
expected=1 if a.baseline else 0
if any(code!=expected for code in results):raise SystemExit(f'Expected exit {expected}, observed {results}')
print('VERIFIED RED' if a.baseline else 'VERIFIED GREEN')
