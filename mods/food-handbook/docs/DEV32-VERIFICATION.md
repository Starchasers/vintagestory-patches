# Food Handbook 0.3.2: ACA dev32 verification

## Scope and cause

Only `mods/food-handbook` was changed. No game/save deployment, registry mutation, git commit, push or PR. This release does not add PlayerModelLib patches.

`mY6aN/client-main.log.issues.txt` records the caught disable warning at original log lines 666 and 1300: `Unknown ACA assembly: ingredient relocation requires the exact reviewed dev.29 binary`. This is the addon's explicit fail-closed gate, not evidence that this addon crashed the game.

Nested ACA DLLs from `5yy7f` and `xM7Ei` both hash to `DFEA2335E2F61616974293C7EE03D955366E318C959252F475597EF2B0B9F471` (dev32). The older dev29 binary from `SKzJ3` hashes to `8F6CB3C873F39CC2E3B898AA538015370608547B6F4D34A0FBDAE51EC255406B`. Exact IL review is documented in [ACA-DEV32-IL-REVIEW.md](ACA-DEV32-IL-REVIEW.md): ingredient helper and generated predicates are identical after excluding RVA comments; the reviewed Postfix changes only the pie preview cap from 48 to 12, before the intercepted helper call. The adapter leaves that cap intact. Both exact hashes are accepted; no version-range or arbitrary binary acceptance was added. The minimum ACA dependency remains dev29 intentionally.

## Commands actually exercised

Working directory: `/home/brunette/projects/vs-pszczoly-112/mods/food-handbook`.

```sh
export DOTNET=/home/brunette/.hermes/cache/scratch/rustic-balance/dotnet/dotnet
export GAME_PATH=/home/brunette/.hermes/cache/scratch/rustic-balance/server
export ACA_PATH="$PWD/evidence/aca-il-review/5yy7f/ACulinaryArtillery.dll"
export ACA_LEGACY_PATH="$PWD/evidence/aca-il-review/SKzJ3/ACulinaryArtillery.dll"
python tools/build.py
```

The existing installed game references identify as **1.22.7**; no replacement SDK was invented. These external DLLs are not redistributed. The source ZIP contains the project's own code, tests and reports, not the extracted provider DLLs or disassemblies.

RED was recorded before changing production acceptance:

```sh
"$DOTNET" run --project tests/Tests.csproj -c Release
```

It failed with exit **134** at `reviewed exact ACA dev32 composition accepted`. See `dev32-tdd-red.txt`. GREEN is `tdd-green.txt`: **43 own-code checks**, including exact dev32 acceptance, preserved dev29 acceptance and rejection of altered/missing/unknown hashes.

The build script executes and records:

- Production Release compilation: **zero warnings/errors**, version **0.3.2.0** (`compile.txt`).
- `tests/Tests.csproj`: **43** policy/projection checks, not active registry execution.
- `tests/Layout/Layout.csproj`: **84** actual game API geometry/input cases plus the original overlap reproducer (`layout-tdd-green.txt`).
- `tests/Sdk/Sdk.csproj`: **6** checks for each exact ACA version (`dev32-sdk-green.txt`, `dev29-sdk-green.txt`). Uses real Harmony CodeInstruction/labels/exception blocks and real ACA helper MethodInfo. Confirms argument ABI, one-call substitution, preserved unrelated instructions, exception/branch placement, and fail-closed zero/two-call cases. No upstream helper is invoked.
- `tools/MetadataCheck`: both exact assemblies, public/static helper ABI, actual decoded Postfix containing exactly one helper call, exact native 1.22.7 IL, source-locked native collector seams, production version and no bundled upstream code (`metadata.txt`, `dev29-metadata.txt`).
- `tools/validate.py`: source contracts, safe archive names, duplicate/CRC checks, production DLL equality, manifest equality and no upstream DLL redistribution (`static-green.txt`, `archive-validation.txt`).

## Reproducibility and artifacts

`tools/package.py` sorts entries and fixes timestamps/permissions. Repeated packaging with the same inputs is compared byte-for-byte; the final SHA-256 values are in `dist/SHA256SUMS`. Determinism here means identical fixed inputs, not identical diagnostic logs across independent machines. The production compiler also uses `Deterministic=true`.

Release outputs:

- `dist/KuboczochFoodHandbook-0.3.2.zip`
- `dist/KuboczochFoodHandbook-0.3.2-source.zip`
- `dist/SHA256SUMS`

## Remaining acceptance boundary

No real client startup, live Harmony detour, ACA recipe/helper execution, active recipe registry, game rendering, navigation/cache/unload or save behavior was exercised. The historical ledgers have not been re-audited as current-pack recipe counts. This release fixes the verified exact-binary compatibility gate and verifies its static composition seam; it is not a claim that every handbook issue is fixed.
