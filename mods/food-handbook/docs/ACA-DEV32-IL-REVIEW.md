# ACA dev29/dev32 handbook composition IL review

## Verdict

The exact bundled dev32 ingredient-for composition remains compatible with dev29's predicate, output-resolution, meal-widget and insertion contracts. **There is a real behavioral change: existing pie previews are capped at 12 instead of 48.** This is not a claim that the complete assemblies or entire modpacks are equivalent. A hash allowlist expansion alone is not the evidence for this conclusion; the actual disassemblies and compiler-generated predicates were compared.

## Exact inputs and method

Read `modpack.zip` under `/home/brunette/.hermes/game-context/vintage-story/1571480359365771304/{pack}/`, then extracted the nested ACA ZIP and its `ACulinaryArtillery.dll` into `../evidence/aca-il-review/`.

| Pack | Nested member | DLL SHA-256 (recomputed) |
| --- | --- | --- |
| `SKzJ3` | `mods/ACulinaryArtillery_2.0.0-dev.29.zip` | `8F6CB3C873F39CC2E3B898AA538015370608547B6F4D34A0FBDAE51EC255406B` |
| `5yy7f` | `mods/ACulinaryArtillery_2.0.0-dev.32.zip` | `DFEA2335E2F61616974293C7EE03D955366E318C959252F475597EF2B0B9F471` |

Used `/home/brunette/.hermes/cache/scratch/rustic-balance/tools/ilspycmd --disable-updatecheck -il -t <type> <dll>` with `DOTNET_ROOT=/home/brunette/.hermes/cache/scratch/rustic-balance/dotnet`. Saved raw IL for `GetHandbookIngredientForPatch`, `Util.HandbookInfoExtensions`, `DoughIngredient`, and `Vintagestory.GameContent.ApiAdditions` for both builds, plus readable decompilations of the first two. C# output has unresolved external-type warnings; the conclusions below were checked against raw IL, not inferred from those warnings.

Programmatic comparison removes **only** `// Method begins at RVA ...` comments. `HandbookInfoExtensions` (including all its generated nested classes/lambdas), `DoughIngredient`, and `ApiAdditions` are then identical. `GetHandbookIngredientForPatch` differs by one instruction operand, `IL_00cf: ldc.i4.s 48` becoming `ldc.i4.s 12`. See `comparison.json` and `semantic-diff.patch` in the evidence directory.

## Reviewed contracts

References below are line numbers in `../evidence/aca-il-review/5yy7f/`; old/new instruction labels remain the same for the reviewed composition methods.

### `GetHandbookIngredientForPatch.Postfix`

- Enumerates existing `MealstackTextComponent`s, reflects `dummySlot`, and only processes previews whose stack block is `BlockPie`. It reads content slot index 5; if expanded pie properties report `PartType == 2`, sets `topCrustType = "full"`. This is preview-stack mutation, not evidence of any live-save mutation. (`GetHandbookIngredientForPatch.il`, lines 159–247.)
- Counts only those pie previews. It queues removal when the counter is greater than 48 in dev29, greater than 12 in dev32, then removes queued components after enumeration. Non-pie meal widgets are not counted or removed by this cap. (`IL_00ca–IL_00dd`, lines 251–265; removal lines 290–310.)
- Calls `ACAHandbookIngredientForComponents`; if its returned list is empty, jumps to return before heading lookup/addition/insertion. **This is not a globally side-effect-free early exit:** pie decoration and trimming have already run. It does not clear unrelated components or force `__result` on this path. (Lines 324–338.)
- Heading predicate is exactly nullable `RichTextComponent.DisplayText == Lang.Get("Ingredient for") + "\n"`; it is not a substring or type-only match. Second predicate is exactly `comp is MealstackTextComponent`. (Generated lambdas, lines 58–103.)
- Without an existing heading: calls `AddHeading(..., ref __result)`, adds clear-float spacing 2, returned components, then spacing 3. With heading: inserts before the first meal widget anywhere in the component list, or at `components.Count - 1` if none exists. The branch does not explicitly set `__result`. No section-boundary restriction is present in this insertion search. (Lines 340–424.)

### `ACAHandbookIngredientForComponents` and predicates

- Clones the inspected ingredient and sets candidate stack size to `Collectible.MaxStackSize * 10`; it does not change the inspected stack's size. (`HandbookInfoExtensions.il`, lines 1778–1791.)
- Kneading selection is `recipe.Ingredients.Any(ing => ing.GetMatch(maxstack, true) != null)`. Simmer selection is `recipe.Ingredients.Any(ing => ing.SatisfiesAsIngredient(maxstack, true))`. Both retain stack-size checks. (`b__2/b__6`, lines 447–505; `b__4/b__7`, lines 507–563.)
- `DoughIngredient.GetMatch(stack)`'s optional `checkStackSize` default is **true** in both builds; it returns null for a null stack, otherwise the first `Inputs` entry whose `SatisfiesAsIngredient(stack, checkStackSize)` succeeds. Thus calling `GetMatch(candidate)` preserves ACA's explicit `true`, provided the compiled reference is this reviewed contract. (`DoughIngredient.il`, lines 87–167.)
- Kneading/simmer resolved outputs feed an `allStacks` filter: non-null resolved outputs are compared using `allStack.Equals(capi.World, resolvedOutput, GlobalConstants.IgnoredStackAttributes)`. This is attribute-aware stack equality with the engine ignore list, **not code-only equality**. The resulting handbook candidates come from `allStacks`, not directly from the recipe output references. (`HandbookInfoExtensions.il`, lines 565–608 and 741–764; main method lines 1793–1847.)
- Mixing-meal selection is independent: `recipe.CooksInto?.ResolvedItemStack == null && recipe.Ingredients.Any(ingred => ingred.GetMatchingStack(originalStack) != null)`. It uses the original inspected stack, not the enlarged clone, for that predicate. A mixing recipe with a non-null resolved `CooksInto` is excluded from this meal path; this method does not contribute its ordinary resolved output. (`b__1/b__10`, lines 610–684; main method lines 1848–1856.)
- Returns a new empty component list only when **both** the matched ordinary-output candidate list and matching mixing-meal list are empty. A meal-only match must not be discarded. (Lines 1857–1875.)
- Ordinary outputs use native `SlideshowItemstackTextComponent` widgets and `PageCodeForStack` callbacks. Mixing meals use `BlockMeal.RandomMealBowl`, a native `MealstackTextComponent` constructor (size 40; enum value 1; integer 6; bool false; enlarged candidate as last argument), and a callback opening `handbook-mealrecipe-` + recipe code. These are native meal renderers, not plain item icons. (Lines 1880–1989; callbacks lines 686–706 and 799–819.)

## Compatibility implications and limits

Preserve `SatisfiesAsIngredient(candidate, true)`, `GetMatch(candidate)`/explicit true, ignored-attribute stack equality, independent meal matching and native meal widgets. Do not equate an empty ordinary-output list with an empty ACA contribution. Do not move an empty-result return ahead of any preview mutations that are intended to remain ACA-compatible. If replacing the whole postfix, consciously preserve or supersede the **dev32 pie cap of 12**, rather than assuming dev29's 48 remains current.

This review establishes static compatibility of these exact ACA composition paths and directly inspected helpers. It does not prove complete semantic equivalence with a replacement implementation, runtime Harmony ordering, graphical behavior, other mods' patches, or game/save behavior. No game was started, saves accessed, git commands run, or source/tests/build files modified.
