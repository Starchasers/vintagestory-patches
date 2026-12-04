# Pszczoly 1.12 Compatibility 1.0.0

Reviewed **test build** for Pszczoly 1.12.1-pre / Vintage Story 1.22.7, 152 nested mod archives.
Pack SHA-256: `c0c37d43796b32e7e50f40b270fb6c7da1fc748608ca890a9cd585bb972a1796`.

## Installation and rollback

Add `pszczoly112compat_1.0.0.zip` to **both client and server Mods**. Keep the provider mods; do not edit their ZIPs. Remove this addon and restart to undo its in-memory repairs. This is not a save migration: retain a pre-upgrade backup and test a world copy. Removing the addon does not undo gameplay or items saved during testing.

Package: **18,285 bytes**, SHA-256 `7c76883f7843b4fc88752adbaaf3ba946147f5831fe822513446a1e59c9f3711`. Two independent clean Release builds produced identical archives. Only `modinfo.json` and `Pszczoly112Compat.dll` are bundled, not SDK/provider assemblies.

## Repairs

- Restore EF pumpkin hardtack/roasted-grain and FGC veryaged side-part variants rather than deleting valid recipes. Reuse existing AoG/CoreOfArts pumpkin and native veryaged-plank textures.
- Repair Meals fennel bake-state, compote pressed-fruit cider paths and SimpleTea ghostpipe colors. Gate only the orphan acorn syrup recipe when its optional provider is absent.
- Restrict Saucealot **named** ACA simmer-recipe wildcard mappings to supported products. Preserve recipe counts, intended ingredients, quantities and outputs.
- Preserve all 13 FGC framerack accents, 13 primary woods and four beeframe ingredient alternatives. Preserve all six candy templates and valid roasted-grain expansions; exclude only undeclared pumpkin candy, not pumpkin grain.
- Correct three Saucealot pie-patch asset targets and make the obsolete Equus hay-bed removal mutually exclusive with Cartwright's removal, retaining attachment additions.
- Replace Combat Overhaul Fork's primitive-array-traversing dependency JSONPath scans with the same intended transformation over actual dependency objects, including case spellings and inverted dependencies.
- Repair bear/pig AI and health schema by task role, not brittle array position, retaining authored health/damage/tier/parry values.
- Consolidate Temporal Symphony's conflicting named animation overrides inside its authoritative replacement while retaining unique animations.
- Use native cube geometry for explicitly full-cube ChiselTools tiles. Disable only the accidentally instantiated bare vanilla club when the fork intentionally empties its variants and supplies replacement clubs.
- Match Bricklayers fired cup/mug drink portions to their authored fractional capacities.
- Supply unique stable smithing codes, including wildcard-expanded copper/iron identities, without changing patterns or materials.
- Repair proven Equus, Heraldry/Capes and Saucealot texture references, CoreOfArts cloth wildcard scope, and crossed FGC handbook tags. Do not invent artwork.
- Remove CaveSymphony's redundant client channel registration while retaining packet/event delivery and finalize callback. Exact provider DLL hash required.
- Repair Commercially's absent lazily-created mesh dictionary at disposal; preserve actual mesh disposal and avoid duplicate disposal of aliased meshes. **No CommonLib patch**: prior attribution to CommonLib ordering was incorrect.

## Loader and shutdown ordering

The exact 1.22.7 engine loader was inspected and exercised. Enabled assemblies are loaded before ascending `StartPre`; disposal traverses the same list **forward**.

- `StartPre`, `double.MinValue`: install exact-provider lifecycle adapters.
- Native compatibility remapping: `0.04`.
- Patch-definition/schema repair: **0.048**.
- JsonPatchesLib: `0.049`; native JSON patch loader: `0.05`.
- Composed asset/variant/recipe repair: **0.19**, before native variant construction (`0.2`) and recipe registration (`1.0`).
- Cleanup `Dispose`, `double.MaxValue`: release adapters after providers dispose. Shared server/client leases keep patches until their last consumer finishes; independent source assemblies are tracked by exact method identity.

Lifecycle absence is silent when optional providers are not enabled. Changed/unsupported provider binaries produce explicit Error-level refusals. No log filtering is installed. Asset repair handles actual mod IDs separately from asset domains and compatibility aliases retaining original `IAsset.Location`.

## Verification

- **71 contract assertions**: all 24 original retarget operations, 8 originally valid exact-pack mutations, 5,322 dependency arrays, 96 positive synthetic combinations and real ModSystem phase dispatch.
- **51 native recipe/preservation assertions**: all authored FGC alternatives, six candy templates, exact ACA wildcard boundaries, optional providers and idempotence. Negative controls reproduce aged-only/candy-loss regressions with 8/2 failures respectively.
- **71 lifecycle assertions**: exact provider Harmony hooks, actual loader dispatch/forward disposal, either server/client teardown order, source-assembly leases, hash refusal, handshake/callback preservation and real native mesh cleanup.
- **96 client/server visual-asset assertions** in the final focused runner; exact client archive provenance, geometry/atlas checks and native shape consumption. This is not rendered gameplay.
- Full JSON composition fixture: server **20,191 failed JSONPath applications / 4 patch errors → 0 / 0**; client **20,183 / 0 → 0 / 0**. These are fixture measurements, **not live-log totals**. The fixture lacks client textures and does not invoke every provider callback. Separate visual probes use the exact client archive.
- Production Release: **0 warnings / 0 errors**. Deterministic independent rebuilds. No existing save opened or modified.

### Reproduction

Use .NET 10 and exact licensed 1.22.7 SDK/provider inputs; none are redistributed. Set `SDK`, `DOTNET`, `PACK`, `TMPDIR` and `EXACT_CLIENT_TAR` to absolute local paths.

```sh
python build.py --game-dir "$SDK" --dotnet "$DOTNET" --scratch "$TMPDIR/pszczoly-build"
python tests/verify.py --pack "$PACK" --game-dir "$SDK" --dotnet "$DOTNET" --scratch "$TMPDIR/pszczoly-probe" --baseline
python tests/verify.py --pack "$PACK" --game-dir "$SDK" --dotnet "$DOTNET" --scratch "$TMPDIR/pszczoly-probe"
python tests/recipes.py --pack "$PACK" --game-dir "$SDK" --dotnet "$DOTNET" --scratch "$TMPDIR/pszczoly-recipes"
python tests/visual-current.py "$PACK" "$EXACT_CLIENT_TAR" "$SDK" "$DOTNET"
```

For lifecycle tests extract exact `CaveSymphony.dll` and `Commercially.dll` from the pack into a private `PROVIDERS` directory as `CaveSymphony_1.2.2-CaveSymphony.dll` and `commercially_0.1.1-Commercially.dll`:

```sh
"$DOTNET" run --project tests/lifecycle.csproj -c Release -p:GameDir="$SDK" -p:ProviderDir="$PROVIDERS" -- "$SDK" "$PROVIDERS"
```

## Remaining limitations

All 47 original log families received a disposition; this does **not** mean all are fixed. Raw logs, save mapping dumps, game binaries, decompiled provider code and private research caches are deliberately excluded from publication. See `../../docs/pszczoly-112-delivery.md` for final release-level instructions and the sanitized warning disposition.

Unresolved: intended JuicyOres alum and FGC earthy-orange artwork; historical save collectible mappings; trough atlas discrepancies, translations, late tag registrations, metadata diagnostics and tick stalls requiring fresh runtime evidence. The anonymous barrel failure was traced to FGC `recipes/barrel/langstrothparts.json` → `langstrothside-veryaged`; native reproduction confirms the restored counterpart resolves that boundary.

Fresh graphical/client-server testing remains required, including earthquakes, reconnect/rejoin, shutdown, Temporal Symphony animation blending, cooking/FGC interactions, and existing-world roof materials. This is a tested compatibility build, **not certification of a perfect game**.
