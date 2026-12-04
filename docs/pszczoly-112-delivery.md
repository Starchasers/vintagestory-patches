# Pszczoly 1.12.1-pre: reviewed test delivery

## Readiness

**Ready for backed-up, copied-world acceptance testing. Not certified for production; not warning-free.**

Baseline: `Pszczoly 1.12.1-pre`, VS **1.22.7**, 152 mods; pack SHA-256 `c0c37d43796b32e7e50f40b270fb6c7da1fc748608ca890a9cd585bb972a1796`. Provider ZIPs match 1.12.0-pre; PML tessellation fix is intentionally removed. Updated user configs are retained unchanged. No existing game world was opened or modified while preparing these patches.

Single integration PR: pending publication; query `gh pr view fix/pszczoly-1.12-compat --repo Starchasers/vintagestory-patches` if this line has not yet been updated.

The Quiet Rough Seas gitlink pins reviewed source commit `c228f9761cf87ecc86e5ee9246d95cf779aa8577` in `Starchasers/vintagestory-quietroughseas`. Only one integration PR is created: QRS implementation lives on a separately pushed source branch, not in an additional PR or vendored copy. Preserve the existing repository's attribution; no new license grant is asserted for inherited QRS code.

## Install: three ZIPs

Final files are under `releases/pszczoly-1.12.1-pre/`. Check `SHA256SUMS` and `manifest.json` there. Do not mix earlier candidate builds with these files.

1. **Replace** `KuboczochFoodHandbook-0.3.1.zip` with **`KuboczochFoodHandbook-0.3.2.zip`** on client and server wherever the old mod was installed.
   - SHA-256 `ddb53d039ea50bc4a09302560fe1f58e50ebe2aa160201dd1151645a036a04b7`.
2. **Replace** `quietroughseas_1.8.4.zip` with **`quietroughseas_1.8.5.zip`** on client and server.
   - SHA-256 `4bee4ca00a53bb8ff80b4c6170371b196968c1728e71e4ed08984b556c7b058e`.
3. **Add** **`pszczoly112compat_1.0.0.zip`** on client and server.
   - SHA-256 `7c76883f7843b4fc88752adbaaf3ba946147f5831fe822513446a1e59c9f3711`.

Keep one installed version of each mod ID. Keep all other 1.12.1-pre provider mods and configs unchanged. **Do not restore `pmltessellationfix`.** Do not remove Stopper Return, corpse-hover or other custom fixes merely because this addon is present. No separate CaveSymphony/Commercially replacement ZIPs are needed: their narrow exact-binary adapters are inside the new compatibility addon.

Shut game/server down before replacing files. Back up the entire pre-upgrade world and configs, then test a **copy**. Preserve that backup outside the game save directory. Removing these addons does not reverse anything saved during testing.

## What was tested

- Food Handbook: independent exact ACA dev29/dev32 IL comparison, 43 policy assertions, 84 native geometry cases, 6 SDK transpiler checks per provider version, both metadata contracts. The transpiler unit stream is synthetic; it does not prove executable Postfix/rendering in a running world.
- QRS: 59 actual startup/lifecycle assertions, including separately compiled source contexts, rollback/retry and foreign-patch preservation; 415 older regression assertions, 2,000 seeded current-projection cases and 24 intended negative controls. Two deterministic packaging tests pass.
- Compatibility addon: 71 contracts, 51 native recipe/preservation assertions, 71 lifecycle assertions and 96 client/server visual-asset assertions. Recipe review regressions have explicit negative controls. Exact engine loader startup/disposal dispatch tested in a controlled constructor-bypassed fixture.
- Native JSON-patch fixture: server 20,191 failed path applications / 4 patch errors → 0 / 0; client 20,183 / 0 → 0 / 0. **These are fixture counts, not counts of errors removed from live logs.** All originally valid retarget mutations were checked against native evaluation.
- Release build: zero compiler warnings/errors; CRC, unique mod IDs and checksums checked; independent compatibility rebuilds byte-identical.

No complete graphical game session, production server, real network socket, actual saved-world upgrade or full provider database initialization was exercised. Automated tests are evidence for the repairs, not a perfection certificate.

## Remaining issues and evidence gaps

The sanitized `pszczoly-112-warning-disposition.json` covers **all 47 original log families**. It contains no raw user logs, save mapping dump or decompiled provider code. Not every family is a defect or repaired.

Three unresolved blocker families:

- **JuicyOres alum texture**: provider generates missing `game:item/resource/ungraded/alum`; intended artwork is not established. No speculative substitute included.
- **FGC earthy-orange hive-top texture**: provider generates missing `game:block/clay/earthyorangeclay`; intended artwork is not established. No guessed color replacement included.
- **Historical save registry mappings**: logs contain 1,300 distinct missing block codes and 192 item codes, largely for removed providers. These are registry mappings, **not counts of destroyed objects**. Recovering content needs original providers/save evidence and an explicit migration decision; do not overwrite the old save.

Runtime follow-ups include trough atlas dimensions, metadata/translation diagnostics, client-only asset probes, late tag registrations and tick stalls. Historical engine/mod crashes remain historical rather than being misrepresented as a failure of this new startup. The anonymous barrel error is now traced to FGC `langstrothparts.json` → `langstrothside-veryaged` and covered by the counterpart repair.

Existing plate-built VS Roofing roofs still need copied-save inspection. ACA recipes/stoppers, UDL/HandbookOptimizer, Welfare's new defaults and Real Smoke's new capacity key require behavioral acceptance despite matching static contracts. Real Smoke 2.x and Welfare config changes already present in the user's 1.12.1-pre are not silently changed again.

## Visual, behavior and log acceptance checklist

1. Launch the copied world. Check the mod list has the three expected versions, no duplicate IDs, and no PML tessellation fix. Retain all startup warnings; do not hide them.
2. Open handbook and navigate ACA food/process sections, headings, recipe previews and related links. Confirm no adapter-disabled message and no blank/broken rendering.
3. Cook/mix representative EF/Meals/Saucealot foods; inspect candy grain choices, FGC wood variants/parts, SimpleTea and restored recipes. Check quantities and outputs, not just recipe presence. Test bottle/cork/stopper returns.
4. Check horse juvenile, Heraldry/capes, coated meats, ChiselTools tiles, cups/mugs and food textures visually. Specifically capture alum, earthy-orange hive tops and troughs if still incorrect. Check held/dropped/inventory states.
5. Row boats in first/third person, mount/dismount and reconnect; verify animations, swimming/current behavior and no stuck movement. Check player/observer animation transitions.
6. Inspect existing roofs, especially metal-plate builds, then construct a test roof. Do not approve migration based only on new construction.
7. Test smoke racks, smoke flow/capacity and food transformations. Test displays, preservation/freshness, sunlight and handbook display entries.
8. Check animals/medicine, feeding, pregnancies/riding where applicable and accessible carcasses. Do not leave valuable animals unattended during the test.
9. Exercise death/downed/heal, corpse inventory hover, reconnect while affected, emotes and combat transitions.
10. If practicable trigger/observe a CaveSymphony quake and confirm effects still arrive. Test disconnect/rejoin and a second world load in the same process.
11. Save, leave the world and exit game/server **normally** to capture disposal failures. Restart/reload the copy and repeat representative interactions.
12. Upload a fresh **complete client + server log archive after exit**, plus screenshots and reproduction steps for remaining visual/behavioral issues. Include exact mod versions and whether testing single-player or dedicated server. Do not paste credentials/private connection data into public issues.

Stop testing and preserve evidence if new crashes, missing content, broken interactions or unexpected world changes occur. A clean fixture or absence of one warning does not prove this acceptance checklist passed.

## Scheduled handoff

User requested delivery and mention in Discord thread `1578334145313112064` on **4 December 2026 at 18:00 Europe/Warsaw**. Deliver the three files above with this checklist and the single PR URL. Explicitly retain the unresolved limitations; request fresh logs after the in-game test and normal shutdown.
