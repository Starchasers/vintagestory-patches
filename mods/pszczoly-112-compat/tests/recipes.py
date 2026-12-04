#!/usr/bin/env python3
"""Run exact-archive C# asset composition tests; build products stay in scratch."""
import argparse
import hashlib
import io
import json
from pathlib import Path
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parent
p = argparse.ArgumentParser()
p.add_argument('--game-dir', required=True, type=Path)
p.add_argument('--dotnet', default='dotnet')
p.add_argument('--scratch', required=True, type=Path)
p.add_argument('--pack', required=True, type=Path)
p.add_argument('--baseline', action='store_true')
p.add_argument('--review-regression', choices=('aged', 'candy'), help='negative control: reproduce the reviewed gameplay-loss bug')
a = p.parse_args()
work = a.scratch.resolve()
work.mkdir(parents=True, exist_ok=True)
assets = {}
for category in ('itemtypes', 'blocktypes', 'worldproperties'):
    for path in (a.game_dir / 'assets/survival' / category).rglob('*.json'):
        assets['game:' + path.relative_to(a.game_dir / 'assets/survival').as_posix()] = path.read_text(encoding='utf-8-sig')
with zipfile.ZipFile(a.pack) as pack:
    names = [n for n in pack.namelist() if n.startswith('mods/') and n.endswith('.zip')]
    for name in names:
        with zipfile.ZipFile(io.BytesIO(pack.read(name))) as mod:
            if 'aculinary' in name.lower():
                for dll in mod.namelist():
                    if dll.endswith('ACulinaryArtillery.dll'):
                        (work / 'ACulinaryArtillery.dll').write_bytes(mod.read(dll))
            for name in mod.namelist():
                parts = name.split('/')
                if len(parts) > 3 and parts[0] == 'assets' and parts[2] in ('itemtypes', 'blocktypes', 'worldproperties', 'recipes', 'compatibility') and name.endswith('.json'):
                    assets[parts[1] + ':' + '/'.join(parts[2:])] = mod.read(name).decode('utf-8-sig')
(work / 'assets.json').write_text(json.dumps(assets))
print('pack SHA256:', hashlib.sha256(a.pack.read_bytes()).hexdigest(), flush=True)
cmd = [a.dotnet, 'run', '--project', str(ROOT / 'recipes.csproj'), '--artifacts-path', str(work / 'build'), f'-p:GameDir={a.game_dir.resolve()}', f'-p:CulinaryAssembly={work / "ACulinaryArtillery.dll"}', '--', str(work / 'assets.json'), str(a.game_dir.resolve())]
if a.baseline:
    cmd.append('--baseline')
if a.review_regression:
    cmd.append('--review-' + a.review_regression)
raise SystemExit(subprocess.run(cmd).returncode)
