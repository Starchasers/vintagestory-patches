# RecipesRepair evidence

## Scope and integration

Only `src/RecipesRepair.cs` and `tests/recipes*` were added. No lifecycle file was changed.
Call `Pszczoly112Compat.RecipesRepair.Apply(api)` from the owning mod's **late AssetsLoaded**, before native AssetsFinalize. The class uses `api.Assets.GetMany`, Newtonsoft JSON, and UTF-8 `IAsset.Data` writes. There is no Harmony patch, registered-recipe deletion, or world/save edit.

Exact archive tested:

- `/home/brunette/.hermes/game-context/vintage-story/1571480359365771304/5yy7f/modpack.zip`
- SHA256 `c0c37d43796b32e7e50f40b270fb6c7da1fc748608ca890a9cd585bb972a1796`
- API/Newtonsoft/native base assets from the supplied `rustic-balance/server` SDK; ACA mapper from **the bundled ACulinaryArtillery.dll**, not another release.

## Repairs

- **EF pumpkin:** add `pumpkin` to the hardtack type axis (all existing baking states compose normally) and roastedgrain. Supply a pumpkin-only roastedgrain texture override to `game:block/food/grain/pumpkin-pile`; the original EF domain has no pumpkin pile. The exact pack's ArtOfGrowing and CoreOfArts both supply this texture and all three pumpkin bread textures used by hardtack. Existing grain textures remain the fallback.
- **EF Meals fennel:** raw/chopped fennel definitions already exist. The salad's two cooked fennel references omitted the final bake-state axis. Append `-*`, matching the module's existing cold-pasta convention; do not invent extra fennel definitions.
- **EF Meals compote:** redirect the five explicitly nonexistent native fruit-cider alternatives to their corresponding EF strongwine portions. Strongwine is already a supported syrup-base ingredient in this recipe. Preserve the fruit texture mappings and recipe itself.
- **Saucealot:** the bundled `SimmerRecipe.GetNameToCodeMapping` uses `AllowedVariants` but not ingredient `SkipVariants`. Materialize a deterministic supported-output whitelist, subtracting ingredient exclusions and the five invalid native cider fruits. Apply it to both ordinary and EF compatibility recipe paths. Final output variants include native worldproperty fruits plus explicit states, less output `skipVariants`; this does not fabricate grain/mead reductions or forbidden fruit outputs. Existing recipe objects remain present.
- **FGC:** its plank wildcard includes `veryaged`, but the side item's `primary` variant group only explicitly adds `aged` to the wood worldproperty. Add `veryaged`, with a native `game:block/wood/planks/veryaged` texture override (no erroneous `veryaged1` suffix).
- **SimpleTea:** replace removed `game:flower-ghostpipe-free` with the three native `ghostpipewhite`, `ghostpipepink`, and `ghostpipered` free variants, preserving the ingredient's other metadata.
- **Optional Acorns:** EF already disables the acorn-breaded item and other acorn recipes when `acorns` is absent, but omitted `recipes/kneading/acorns/acornbreadedvegetablesyrup.json`. Gate only the three recipes in that orphan file, using boolean `enabled: false`; preserve them when the provider is present. No general syrup recipes are disabled.

## Reproduction and real results

```sh
python tests/recipes.py --baseline  # deliberately RED, exits 1
python tests/recipes.py             # GREEN, exits 0
```

Run from the owning mod directory, or use the script's absolute path. Paths default to the supplied environment; `--pack` selects a different archive. Builds/extracted fixtures stay under the scratch directory, not this source tree.

- **RED:** 14 failures out of 15 baseline checks (`1/15` passes). The unmodified native ACA boundary-probe mappings include unsupported states.
- **GREEN:** `26/26 checks passed; failures=0; baseline=False`.
- Executes the real `Apply(ICoreAPI)` against API interface proxies and actual asset bytes, not a Python reimplementation of the repair.
- Executes the bundled ACA native wildcard mapper using deliberately seeded boundary-probe `Item` objects. Repaired wine reduction yields 101 supported probe expansions and syrupglaze 48, with no unsupported probe output. These are **test probe counts**, not production recipe counts or a measured disappearance of the 55 startup warnings.
- Asserts counterpart states, fennel references, colored ghostpipes, cider redirects, explicit texture paths, preserved recipe array counts (including compatibility files), unchanged unrelated asset bytes, byte-for-byte idempotence, provider-present behavior, and absent-owner no-op behavior.
- Focused fixture composition applies Saucealot's exact five-operation EF syrupglaze compatibility patch and reproduces EF's absent-provider acorn-item enabled flag. It does **not** claim to execute the entire game's JSON patch/collectible-registration pipeline or every mod's AssetsLoaded callback.

## Remaining verification / unresolved

No live game/server was launched and native collectible type expansion, texture rendering, and full native recipe `Resolve` have not been integration-tested here. The RED/GREEN asset and native-mapper results are not a claim that a fresh full-pack log is clean. The owning mod must still integrate the requested lifecycle call and perform a fresh startup validation.

The inventory's unnamed barrel-loader unresolved recipe remains unidentified and unchanged. It has no exposed recipe code to justify a semantic edit. No blanket recipe deletion was used to hide it. Pumpkin support assumes the exact pack's AoG/CoreOfArts texture providers, not an arbitrary EF-only installation.
