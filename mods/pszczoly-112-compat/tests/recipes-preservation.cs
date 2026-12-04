using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

public static partial class RecipesTest
{
    static void Preservation(Dictionary<string, byte[]> before)
    {
        const string fgc = "fromgoldencombs:";
        foreach (string path in new[] {"recipes/grid/framerack.json", "recipes/grid/parts/beeframe.json"})
        {
            string key = fgc + path;
            Check(assets[key].Data.SequenceEqual(before[key]), "all authored FGC variants, inputs, quantities and alternatives byte-preserved " + path);
            foreach (JObject recipe in Read(key))
            {
                var native = new Vintagestory.Common.Asset(Encoding.UTF8.GetBytes(recipe.ToString()), new AssetLocation(key), null).ToObject<GridRecipe>();
                var woods = VariantStates(fgc + "itemtypes/beeframe.json");
                var items = woods.Select(w => new Item {Code = new AssetLocation(fgc + "langstrothside-" + w)}).ToList();
                var world = RecipesProxy.Make<IWorldAccessor>((m,a) => m.Name == "get_Items" ? (m.ReturnType.IsArray ? items.ToArray() : items) : m.Name == "get_Blocks" ? new List<Block>() : Default(m.ReturnType));
                var mapping = (Dictionary<string, HashSet<string>>)typeof(GridRecipe).GetMethod("GetNameToCodeMapping", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(native, new object[] { world });
                Check(mapping.Count == 1 && mapping.Values.Single().ToHashSet().SetEquals(woods), "native FGC wildcard preserves all " + woods.Count + " woods for " + native.Output.Code);
            }
        }
        const string candyKey = "expandedfoods:recipes/kneading/candy.json";
        var originalCandy = JToken.Parse(Encoding.UTF8.GetString(before[candyKey]));
        var candy = Read(candyKey);
        var normalized = candy.DeepClone();
        foreach (var ingredient in normalized.SelectTokens("$..inputs[*]").OfType<JObject>()) ingredient.Remove("allowedVariants");
        Check(JToken.DeepEquals(originalCandy, normalized), "all six original candy recipes and every ingredient quantity/alternative/output unchanged");
        var grain = VariantStates("expandedfoods:itemtypes/food/roastedgrain.json");
        var candyStates = VariantStates("expandedfoods:itemtypes/food/mixing/candy.json");
        var grainItems = grain.Select(g => new Item { Code = new AssetLocation("expandedfoods:roastedgrain-" + g) }).ToList();
        var grainWorld = RecipesProxy.Make<IWorldAccessor>((m,a) => m.Name == "get_Items" ? (m.ReturnType.IsArray ? grainItems.ToArray() : grainItems) : m.Name == "get_Blocks" ? new List<Block>() : Default(m.ReturnType));
        foreach (JObject recipe in candy.Children<JObject>().Where(r => ((string)r["output"]?["code"])?.Contains("{grain}") == true))
        {
            var native = recipe.ToObject<ACulinaryArtillery.DoughRecipe>();
            var mapping = native.GetNameToCodeMapping(grainWorld);
            var values = mapping["grain"].ToHashSet();
            Check(values.SetEquals(new[] {"spelt","rice","flax","rye","amaranth","sunflower"}), "native ACA salted/unsalted candy retains all six authored roasted-grain inputs (no invented pumpkin candy)");
            Check(values.All(v => candyStates.Contains("roasted" + v)), "native candy expansion resolves every still-declared output including roastedflax/amaranth/spelt");
        }
    }
}
