using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

namespace Pszczoly112Compat
{
    /// <summary>Late AssetsLoaded repair, before native collectible/recipe registration.
    /// Changes the asset bytes, not registered recipes or cached collectible instances.
    /// Missing owners are no-ops; no recipe objects are deleted.</summary>
    public static class RecipesRepair
    {
        public static void Apply(ICoreAPI api)
        {
            var assets = new Dictionary<string, IAsset>(StringComparer.Ordinal);
            foreach (string category in new[] { "itemtypes", "worldproperties", "recipes", "compatibility" })
                foreach (IAsset asset in api.Assets.GetMany(category))
                    if (asset.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                        assets[asset.Location.Domain + ":" + asset.Location.Path] = asset;

            var parsed = new Dictionary<string, JToken>(StringComparer.Ordinal);
            JToken Read(string key)
            {
                if (!assets.TryGetValue(key, out IAsset asset)) return null;
                if (!parsed.TryGetValue(key, out JToken token))
                {
                    try { token = JToken.Parse(Encoding.UTF8.GetString(asset.Data).TrimStart('\uFEFF')); }
                    catch (JsonException ex)
                    {
                        api.Logger.Warning("[pszczoly112compat] RecipesRepair left malformed asset {0} unchanged: {1}", key, ex.Message);
                        return null;
                    }
                    parsed[key] = token;
                }
                return token;
            }
            void Edit(string key, System.Action<JToken> edit)
            {
                JToken token = Read(key);
                if (token == null) return;
                string before = token.ToString(Formatting.None);
                edit(token);
                string after = token.ToString(Formatting.None);
                if (before != after) assets[key].Data = Encoding.UTF8.GetBytes(after);
            }
            void AddState(string key, string group, string state)
            {
                Edit(key, token => {
                    var g = token["variantgroups"]?.Children<JObject>().FirstOrDefault(v => (string)v["code"] == group);
                    if (g?["states"] is JArray states && !states.Values<string>().Contains(state)) states.Add(state);
                });
            }
            HashSet<string> Variants(string key)
            {
                JToken token = Read(key);
                var result = new HashSet<string>(StringComparer.Ordinal);
                // Output axes are checked by membership; worldproperty states are additive.
                foreach (var group in token?["variantgroups"]?.Children<JObject>() ?? Enumerable.Empty<JObject>())
                {
                    foreach (string state in group["states"]?.Values<string>() ?? Enumerable.Empty<string>()) result.Add(state);
                    string property = (string)group["loadFromProperties"];
                    if (property != null)
                    {
                        var location = new AssetLocation(property);
                        JToken prop = Read(location.Domain + ":worldproperties/" + location.Path + ".json");
                        foreach (string state in prop?["variants"]?.Children<JObject>().Select(v => (string)v["code"]) ?? Enumerable.Empty<string>())
                            if (state != null) result.Add(state);
                    }
                }
                foreach (string skip in token?["skipVariants"]?.Values<string>() ?? Enumerable.Empty<string>())
                    if (skip.StartsWith("*-", StringComparison.Ordinal)) result.Remove(skip.Substring(2));
                return result;
            }

            // These are already requested by EF's pumpkin-seed/flour recipes. Extend both output
            // definitions so native variant composition also supplies bake1..bake4, not just raw.
            AddState("expandedfoods:itemtypes/food/mixing/hardtack.json", "type", "pumpkin");
            AddState("expandedfoods:itemtypes/food/roastedgrain.json", "type", "pumpkin");
            Edit("expandedfoods:itemtypes/food/roastedgrain.json", token => {
                // EF has no roasted pumpkin pile texture; use the pack's AoG/CoreOfArts seed pile.
                if (token["textureByType"] == null && token["texture"] is JObject fallback)
                    token["textureByType"] = new JObject { ["*"] = fallback.DeepClone() };
                if (token["textureByType"] is JObject textures && textures["*-pumpkin"] == null)
                    textures.AddFirst(new JProperty("*-pumpkin", new JObject { ["base"] = "game:block/food/grain/pumpkin-pile" }));
            });

            // Keep both salted/unsalted candy templates and every authored sweetener/input.
            // Pumpkin roasted grain is valid for other recipes but EF declares no pumpkin candy.
            // ACA ignores SkipVariants, so constrain expansion to the actual candy output axis.
            var candyTypes = Variants("expandedfoods:itemtypes/food/mixing/candy.json");
            var candyGrains = Variants("expandedfoods:itemtypes/food/roastedgrain.json")
                .Where(grain => candyTypes.Contains("roasted" + grain)).OrderBy(v => v, StringComparer.Ordinal).ToArray();
            if (candyGrains.Length > 0)
                Edit("expandedfoods:recipes/kneading/candy.json", token => {
                    foreach (var ingredient in token.SelectTokens("$..inputs[*]").OfType<JObject>())
                        if ((string)ingredient["code"] == "expandedfoods:roastedgrain-*" && (string)ingredient["name"] == "grain")
                        {
                            var allowed = candyGrains.AsEnumerable();
                            if (ingredient["allowedVariants"] is JArray existing) allowed = allowed.Intersect(existing.Values<string>());
                            ingredient["allowedVariants"] = new JArray(allowed);
                        }
                });

            // FGC expands its plank ingredient over planks, which includes veryaged even though
            // block/wood deliberately doesn't. Match that input with the corresponding side item.
            AddState("fromgoldencombs:itemtypes/langstrothparts/langstrothside.json", "primary", "veryaged");
            Edit("fromgoldencombs:itemtypes/langstrothparts/langstrothside.json", token => {
                // FGC's generic texture uses {primary}1. Native veryaged planks have no numeric suffix.
                if (token["texturesByType"] == null && token["textures"] is JObject fallback)
                    token["texturesByType"] = new JObject { ["*"] = fallback.DeepClone() };
                if (token["texturesByType"] is JObject textures && textures["*-veryaged"] == null)
                    textures.AddFirst(new JProperty("*-veryaged", new JObject { ["primary"] = new JObject { ["base"] = "game:block/wood/planks/veryaged" } }));
            });

            // Fennel variants exist already; the broken references omitted the bake-state axis.
            // Use the same wildcard semantics that this module already uses in pastacold.json.
            Edit("efmealsmodule:recipes/mixing/salad.json", token => {
                foreach (var code in token.SelectTokens("$..validStacks[*].code").ToArray())
                    if ((string)code == "expandedfoods:cookedchoppedvegetable-fennel" || (string)code == "expandedfoods:cookedchoppedvegetable-pickledfennel")
                        code.Replace((string)code + "-*");
            });

            // EF deliberately excludes these fruit ciders. Fermented strongwine is already an
            // accepted syrup-base in this recipe and retains the same fruit/meal texture mapping.
            var excludedCiders = new HashSet<string>(new[] { "saguaro", "gooseberry", "whitecurrant", "redcurrant", "blackcurrant" }, StringComparer.Ordinal);
            Edit("efmealsmodule:recipes/cooking/compote.json", token => {
                foreach (var code in token.SelectTokens("$..validStacks[*].code").ToArray())
                {
                    const string prefix = "game:ciderportion-";
                    string value = (string)code;
                    if (value != null && value.StartsWith(prefix, StringComparison.Ordinal) && excludedCiders.Contains(value.Substring(prefix.Length)))
                        code.Replace("expandedfoods:strongwineportion-" + value.Substring(prefix.Length));
                }
            });

            // Since 1.22 ghostpipe has three native color variants, not the removed uncolored code.
            Edit("simpletea:recipes/cooking/tea.json", token => {
                foreach (var stack in token.SelectTokens("$..validStacks[*]").OfType<JObject>().ToArray())
                {
                    if ((string)stack["code"] != "game:flower-ghostpipe-free" || !(stack.Parent is JArray list)) continue;
                    foreach (string color in new[] { "white", "pink", "red" })
                    {
                        string code = "game:flower-ghostpipe" + color + "-free";
                        if (list.Children<JObject>().Any(s => (string)s["code"] == code)) continue;
                        var copy = (JObject)stack.DeepClone(); copy["code"] = code; stack.AddBeforeSelf(copy);
                    }
                    stack.Remove();
                }
            });

            // ACA GetNameToCodeMapping honors AllowedVariants but ignores ingredient SkipVariants.
            // Whitelist the intersection with actual output definitions instead of generating
            // nonsensical grain/mead reductions or outputs that Saucealot explicitly excludes.
            // Compatibility assets are included for loaders that retain their original location.
            foreach (string family in new[] { "winereduction", "syrupglaze" })
            {
                string target = "saucealot:itemtypes/liquid/" + family + ".json";
                HashSet<string> output = Variants(target);
                if (output.Count == 0) continue;
                foreach (string key in assets.Keys.Where(k => k.StartsWith("saucealot:", StringComparison.Ordinal) && k.EndsWith("recipes/simmering/" + family + ".json", StringComparison.Ordinal)).ToArray())
                    Edit(key, token => {
                        foreach (var ingredient in token.SelectTokens("$..ingredients[*]").OfType<JObject>())
                        {
                            string code = (string)ingredient["code"];
                            if (code == null || !code.EndsWith("-*", StringComparison.Ordinal) || ingredient["name"] == null) continue;
                            var allowed = new HashSet<string>(output, StringComparer.Ordinal);
                            allowed.ExceptWith(ingredient["skipVariants"]?.Values<string>() ?? Enumerable.Empty<string>());
                            if (ingredient["allowedVariants"] is JArray existing) allowed.IntersectWith(existing.Values<string>());
                            if (code == "game:ciderportion-*") allowed.ExceptWith(excludedCiders);
                            // Other input types are matched by the native wildcard against real
                            // collectibles, so unavailable optional fruits cannot be fabricated.
                            if (allowed.Count == 0)
                            {
                                api.Logger.Warning("[pszczoly112compat] RecipesRepair left {0} unresolved: no supported variants for {1}", key, code);
                                continue;
                            }
                            ingredient["allowedVariants"] = new JArray(allowed.OrderBy(v => v, StringComparer.Ordinal));
                        }
                    });
            }

            // EF already gates the acorn item and its other kneading recipes. This one syrup
            // file was omitted. Gate only that orphan extension, not general syrup kneading.
            if (!api.ModLoader.IsModEnabled("acorns"))
                Edit("expandedfoods:recipes/kneading/acorns/acornbreadedvegetablesyrup.json", token => {
                    foreach (var recipe in token is JArray array ? array.Children<JObject>() : new[] { token as JObject }.Where(r => r != null))
                        recipe["enabled"] = false;
                });
        }
    }
}
