using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

namespace Pszczoly112Compat;

/// <summary>Exact provider schema migrations. No logger interception or world/registry mutation.</summary>
public static class ContractsRepair
{
    const string Retarget = "combatoverhaul:jsonpatches/retarget-combatoverhaul-compat.json";
    static IAsset Find(ICoreAPI api, string location) => api.Assets.TryGet(new AssetLocation(location));
    static void Edit(ICoreAPI api, string location, Action<JToken> edit)
    {
        IAsset asset = Find(api, location);
        if (asset == null) return;
        JToken token = JToken.Parse(Encoding.UTF8.GetString(asset.Data));
        string before = token.ToString(Formatting.None);
        edit(token);
        string after = token.ToString(Formatting.None);
        if (before != after) asset.Data = Encoding.UTF8.GetBytes(after);
    }

    public static void BeforePatches(ICoreAPI api)
    {
        // Temporal Symphony provides a complete animation replacement and a second
        // file appending named overrides to that same array. Merge the overrides by
        // code into the authoritative replacement, so asset enumeration order cannot
        // produce duplicate roar/idle definitions. Preserve all unique animations.
        IAsset animationBase = Find(api, "temporalsymphony:patches/shapes/thunderlord.json");
        IAsset animationOverrides = Find(api, "temporalsymphony:patches/thunderlord/animations.json");
        if (animationBase != null && animationOverrides != null)
        {
            JArray basePatches = JArray.Parse(Encoding.UTF8.GetString(animationBase.Data));
            JArray extraPatches = JArray.Parse(Encoding.UTF8.GetString(animationOverrides.Data));
            JArray animations = basePatches.OfType<JObject>().FirstOrDefault(p => (string)p["path"] == "/animations")?["value"] as JArray;
            if (animations != null)
            {
                bool moved = false;
                foreach (JObject patch in extraPatches.OfType<JObject>().ToArray())
                {
                    if ((string)patch["path"] != "/animations/-" || patch["value"] is not JObject animation) continue;
                    string code = (string)animation["code"];
                    if (code == null) continue;
                    JObject original = animations.OfType<JObject>().FirstOrDefault(a => string.Equals((string)a["code"], code, StringComparison.OrdinalIgnoreCase));
                    if (original != null) original.Replace(animation.DeepClone()); else animations.Add(animation.DeepClone());
                    patch.Remove(); moved = true;
                }
                if (moved) { animationBase.Data = Encoding.UTF8.GetBytes(basePatches.ToString(Formatting.None)); animationOverrides.Data = Encoding.UTF8.GetBytes(extraPatches.ToString(Formatting.None)); }
            }
        }

        // ModCompatibilityUtil (.04) maps by enabled target mod, while retaining the
        // original IAsset.Location. The original nested key therefore remains authoritative.
        Edit(api, "saucealot:compatibility/expandedfoods/patches/pietoppings.json", token =>
        {
            foreach (JObject patch in token.Children<JObject>())
            {
                string target = (string)patch["file"];
                if (target == null || !new[]{"saucealot:itemtypes/liquid/chilioil.json", "saucealot:itemtypes/liquid/mayo.json", "saucealot:itemtypes/liquid/tartar.json"}.Contains(target)) continue;
                string actual = target.Replace(":itemtypes/", ":compatibility/expandedfoods/itemtypes/");
                if (Find(api, actual) != null) patch["file"] = actual;
            }
        });
        // Cartwright already removes the single shared legacy bed shape before Equus.
        // Mirror Equus Ferus's existing inverted guard; preserve all slot-specific additions.
        Edit(api, "equusdestrier:patches/wearables.json", token =>
        {
            foreach (JObject patch in token.Children<JObject>())
                if ((string)patch["op"] == "remove" && (string)patch["file"] == "game:blocktypes/wood/bed.json" && (string)patch["path"] == "/attributesByType/bed-hay-*/attachableToEntity/attachedShape")
                {
                    var deps = patch["dependsOn"] as JArray ?? new JArray();
                    if (!deps.OfType<JObject>().Any(d => (string)d["modid"] == "cartwrightscaravan")) deps.Add(new JObject { ["modid"] = "cartwrightscaravan", ["invert"] = true });
                    patch["dependsOn"] = deps;
                }
        });
        if (api.ModLoader.IsModEnabled("combatoverhaulfork"))
        {
            // Replace the fork's 12 broad JSONPath regex passes with the same intended
            // dependency rewrite, visiting only actual object properties. This handles
            // all original key spellings and inverted dependencies without false probes.
            foreach (string category in new[]{"patches/", "jsonpatches/", "compatibility/"})
                foreach (IAsset asset in api.Assets.GetMany(category, null, true))
                {
                    if (!asset.Location.Path.EndsWith(".json") || asset.Location.ToString() == Retarget) continue;
                    JToken token = JToken.Parse(Encoding.UTF8.GetString(asset.Data));
                    bool changed = false;
                    foreach (JProperty prop in ((JContainer)token).DescendantsAndSelf().OfType<JObject>().SelectMany(o => o.Properties()).Where(p => p.Name.Equals("dependsOn", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (prop.Value is not JArray deps) continue;
                        foreach (JObject dependency in deps.OfType<JObject>())
                            foreach (JProperty id in dependency.Properties().Where(p => p.Name.Equals("modid", StringComparison.OrdinalIgnoreCase)))
                                if ((string)id.Value == "combatoverhaul") { id.Value = "combatoverhaulfork"; changed = true; }
                    }
                    if (changed) asset.Data = Encoding.UTF8.GetBytes(token.ToString(Formatting.None));
                }
            IAsset old = Find(api, Retarget);
            if (old != null) old.Data = Encoding.UTF8.GetBytes("[]");
            // Behavioral roles, not mutable array offsets: both melee tasks retain the
            // fork's authored damage/knockback/tier/parry values. No seek task is edited.
            foreach (string animal in new[]{"bear", "pig-wild"})
                Edit(api, "combatoverhaul:jsonpatches/entities/animals/" + animal + ".json", token =>
                {
                    JToken entity = null;
                    string entityLocation = animal == "bear" ? "game:entities/animal/mammal/bear-adult.json" : "game:entities/animal/mammal/hooved/pig-adult.json";
                    if (Find(api, entityLocation) is IAsset source) entity = JToken.Parse(Encoding.UTF8.GetString(source.Data));
                    var tasks = entity?.SelectTokens("$.server.behaviors[?(@.code == 'taskai')].aitasks[?(@.code == 'meleeattack')]").OfType<JObject>().ToArray() ?? Array.Empty<JObject>();
                    var seen = new HashSet<string>();
                    foreach (JObject patch in token.Children<JObject>().ToArray())
                    {
                        string path = (string)patch["path"];
                        if (path == null || !path.Contains("/aitasks/")) continue;
                        string field = path.Substring(path.LastIndexOf('/') + 1);
                        // Both old index paths now identify the same semantic task set.
                        // Scalar damage was already removed by the native 1.22 schema.
                        if ((string)patch["op"] == "remove" && tasks.Length > 0 && tasks.All(t => t[field] == null)) { patch.Remove(); continue; }
                        if ((string)patch["op"] == "replace" && field == "damageTier" && tasks.Length > 0 && tasks.All(t => t[field] == null && t[field + "ByType"] != null))
                        { field += "ByType"; patch["value"] = new JObject { ["*"] = patch["value"].DeepClone() }; }
                        patch["path"] = "/server/behaviors/code=taskai/aitasks/code=meleeattack/" + field;
                        if (!seen.Add(patch.ToString(Formatting.None))) patch.Remove();
                    }
                });
            Edit(api, "combatoverhaul:jsonpatches/entities/animals/_health.json", token =>
            {
                foreach (JObject patch in token.Children<JObject>())
                {
                    string path = (string)patch["path"];
                    if (path == null || !path.StartsWith("/server/behaviors/")) continue;
                    string field = path.Substring(path.LastIndexOf('/') + 1);
                    string file = (string)patch["file"];
                    IAsset source = Find(api, file.EndsWith(".json") ? file : file + ".json");
                    if (source == null) continue;
                    JToken entity = JToken.Parse(Encoding.UTF8.GetString(source.Data));
                    JObject health = entity.SelectTokens("$.server.behaviors[?(@.code == 'health')]").OfType<JObject>().FirstOrDefault();
                    if (health == null) continue;
                    if (health[field] == null && health[field + "ByType"] != null)
                    { field += "ByType"; patch["value"] = new JObject { ["*"] = patch["value"].DeepClone() }; }
                    patch["path"] = "/server/behaviors/code=health/" + field;
                }
            });
        }
    }

    public static void BeforeRegistries(ICoreAPI api)
    {
        // ctTiles is explicitly drawtype=cube with an 'all' texture. The referenced
        // basic/tiles shape is absent; the engine's existing all-textured cube is the
        // exact geometry contract, not invented replacement content.
        Edit(api, "chiseltools:blocktypes/tiles.json", token =>
        {
            if ((string)token["drawtype"] == "cube" && (string)token["shape"]?["base"] == "block/basic/tiles") token["shape"]["base"] = "game:block/basic/cube";
        });
        // The fork intentionally replaces every vanilla club with its own item. Its
        // empty allowedVariants accidentally produces a bare {type} club in 1.22.
        if (api.ModLoader.IsModEnabled("combatoverhaulfork") && Find(api, "game:itemtypes/combatoverhaul/club.json") != null)
            Edit(api, "game:itemtypes/tool/club.json", token =>
            {
                if (token["allowedVariants"] is JArray allowed && allowed.Count == 0) token["enabled"] = false;
            });
        foreach (string name in new[]{"cupcolored", "mugcolored", "mugglazed"})
            Edit(api, "bricklayers:blocktypes/clay/" + name + ".json", token =>
            {
                foreach (JObject props in token.SelectTokens("$..liquidContainerProps").OfType<JObject>())
                {
                    float? capacity = (float?)props["capacityLitres"];
                    if (capacity > 0 && ((float?)props["drinkPortionSize"] ?? 1) > capacity) props["drinkPortionSize"] = capacity;
                }
            });
        // Codes are identifiers only: preserve every pattern, ingredient, output and
        // quantity. Output-derived buckle suffixes survive array reorder/additions.
        foreach (IAsset asset in api.Assets.GetMany("recipes/smithing/", null, true))
        {
            if (!new[]{"walkingstick", "combatoverhaul", "armory", "quiversandsheaths"}.Contains(asset.Location.Domain)) continue;
            JToken token = JToken.Parse(Encoding.UTF8.GetString(asset.Data));
            var recipes = token is JArray a ? a.Children<JObject>().ToArray() : new[]{(JObject)token};
            bool changed = false;
            for (int i = 0; i < recipes.Length; i++)
            {
                JObject recipe = recipes[i];
                string output = (string)recipe["output"]?["code"];
                if (string.IsNullOrEmpty((string)recipe["code"]))
                {
                    string identity = asset.Location.Domain + "-" + asset.Location.Path.Replace("recipes/smithing/", "").Replace(".json", "").Replace('/', '-') + "-" + i;
                    string wildcardName = (string)recipe["ingredient"]?["name"];
                    if (wildcardName != null && ((string)recipe["ingredient"]?["code"] ?? "").Contains('*')) identity += "-{" + wildcardName + "}";
                    recipe["code"] = identity;
                    changed = true;
                }
                else if (asset.Location.ToString() == "quiversandsheaths:recipes/smithing/buckle.json" && (string)recipe["code"] == "quiversandsheaths-buckle-0-part-buckle--metal" && output != null)
                {
                    recipe["code"] = "quiversandsheaths-buckle-" + output.Replace(":", "-"); changed = true;
                }
            }
            if (changed) asset.Data = Encoding.UTF8.GetBytes(token.ToString(Formatting.None));
        }
    }
}
