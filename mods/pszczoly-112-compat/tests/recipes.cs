using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

public class RecipesProxy : DispatchProxy
{
    public System.Func<MethodInfo, object[], object> Call;
    protected override object Invoke(MethodInfo method, object[] args) => Call(method, args);
    public static T Make<T>(System.Func<MethodInfo, object[], object> call) where T : class
    {
        T result = Create<T, RecipesProxy>();
        ((RecipesProxy)(object)result).Call = call;
        return result;
    }
}

public static partial class RecipesTest
{
    static Dictionary<string, IAsset> assets;
    static int checks, failures;
    static JToken Read(string key) => JToken.Parse(Encoding.UTF8.GetString(assets[key].Data));
    static void Check(bool success, string label)
    {
        checks++;
        if (!success) failures++;
        Console.WriteLine((success ? "PASS " : "FAIL ") + label);
    }
    static bool HasState(string key, string group, string state) =>
        Read(key)["variantgroups"].Children<JObject>().Any(g => (string)g["code"] == group && g["states"].Values<string>().Contains(state));
    static HashSet<string> VariantStates(string key)
    {
        var token = Read(key);
        var group = token["variantgroups"][0];
        var states = group["states"].Values<string>().ToHashSet();
        if (group["loadFromProperties"] != null)
        {
            var prop = Read("game:worldproperties/" + (string)group["loadFromProperties"] + ".json");
            states.UnionWith(prop["variants"].Children<JObject>().Select(v => (string)(v["code"] ?? v["Code"])));
        }
        foreach (string skip in token["skipVariants"]?.Values<string>() ?? Enumerable.Empty<string>())
            if (skip.StartsWith("*-")) states.Remove(skip.Substring(2));
        return states;
    }
    static object Default(Type type) => type == typeof(void) ? null : type.IsValueType ? Activator.CreateInstance(type) : null;
    static ICoreAPI Api(bool acorns)
    {
        var manager = RecipesProxy.Make<IAssetManager>((m, a) => {
            if (m.Name == "GetMany") return assets.Where(p => p.Key.Split(':')[1].StartsWith((string)a[0], StringComparison.Ordinal) && (a.Length < 2 || a[1] == null || p.Key.StartsWith((string)a[1] + ":", StringComparison.Ordinal))).Select(p => p.Value).ToList();
            return Default(m.ReturnType);
        });
        var mods = RecipesProxy.Make<IModLoader>((m, a) => m.Name == "IsModEnabled" ? (object)((string)a[0] != "acorns" || acorns) : Default(m.ReturnType));
        var logger = RecipesProxy.Make<ILogger>((m, a) => Default(m.ReturnType));
        return RecipesProxy.Make<ICoreAPI>((m, a) => m.Name == "get_Assets" ? manager : m.Name == "get_ModLoader" ? mods : m.Name == "get_Logger" ? logger : Default(m.ReturnType));
    }
    static void Apply(ICoreAPI api)
    {
        Type t = typeof(RecipesTest).Assembly.GetType("Pszczoly112Compat.RecipesRepair");
        t?.GetMethod("Apply").Invoke(null, new object[] { api });
    }
    public static int Main(string[] args)
    {
        if(args.Length < 2) throw new ArgumentException("Usage: recipes <asset-fixture.json> <exact-1.22.7-sdk> [--baseline]");
        AppDomain.CurrentDomain.AssemblyResolve += (sender, request) => {
            string name = new AssemblyName(request.Name).Name + ".dll";
            string game = System.IO.Path.GetFullPath(args[1]).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
            foreach (string directory in new[] { game, game + "Lib/", game + "Mods/" })
                if (System.IO.File.Exists(directory + name)) return Assembly.LoadFrom(directory + name);
            return null;
        };
        var raw = JsonConvert.DeserializeObject<Dictionary<string, string>>(System.IO.File.ReadAllText(args[0]));
        assets = new Dictionary<string, IAsset>();
        foreach (var pair in raw)
        {
            byte[] data = Encoding.UTF8.GetBytes(pair.Value);
            string key = pair.Key;
            assets[key] = RecipesProxy.Make<IAsset>((m, a) => {
                if (m.Name == "get_Data") return data;
                if (m.Name == "set_Data") { data = (byte[])a[0]; return null; }
                if (m.Name == "get_Location") return new AssetLocation(key);
                return Default(m.ReturnType);
            });
        }
        // Apply Saucealot's exact active EF compatibility patch (five simple add operations).
        foreach (JObject patch in Read("saucealot:compatibility/expandedfoods/patches/syrupglaze.json"))
        {
            string key = (string)patch["file"];
            var target = Read(key);
            string[] path = ((string)patch["path"]).TrimStart('/').Split('/');
            JToken parent = target;
            foreach (string part in path.Take(path.Length - 1)) parent = parent is JArray ? parent[int.Parse(part)] : parent[part];
            if (path.Last() == "-") ((JArray)parent).Add(patch["value"].DeepClone());
            else parent[path.Last()] = patch["value"].DeepClone();
            assets[key].Data = Encoding.UTF8.GetBytes(target.ToString(Formatting.None));
        }
        // Reproduce the exact upstream acorns absent item patch; EF forgot the syrup recipe file.
        const string acornItem = "expandedfoods:itemtypes/food/acorns/mixing/acornbreadedvegetable.json";
        var item = Read(acornItem); item["enabled"] = "false";
        assets[acornItem].Data = Encoding.UTF8.GetBytes(item.ToString(Formatting.None));
        var before = assets.ToDictionary(p => p.Key, p => p.Value.Data.ToArray());
        bool baseline = args.Contains("--baseline");
        if (!baseline) Apply(Api(false));
        // Negative controls reproduce the reviewed gameplay-loss regressions, never shipped.
        if (args.Contains("--review-aged"))
        {
            const string rack = "fromgoldencombs:recipes/grid/framerack.json";
            var racks = new JArray(Read(rack).Children<JObject>().Where(r => ((string)r["output"]?["code"])?.Contains("-aged-east") == true));
            assets[rack].Data = Encoding.UTF8.GetBytes(racks.ToString());
            const string frame = "fromgoldencombs:recipes/grid/parts/beeframe.json";
            var frames = Read(frame);
            foreach (var ingredient in frames.SelectTokens("$..ingredients.*").OfType<JObject>().Where(i => (string)i["name"] == "wood")) ingredient["allowedVariants"] = new JArray("aged");
            assets[frame].Data = Encoding.UTF8.GetBytes(frames.ToString());
        }
        if (args.Contains("--review-candy"))
        {
            const string candy = "expandedfoods:recipes/kneading/candy.json";
            var recipes = Read(candy);
            foreach (var ingredient in recipes.SelectTokens("$..inputs[*]").OfType<JObject>().Where(i => (string)i["name"] == "grain")) ingredient["allowedVariants"] = new JArray("rice", "rye", "sunflower");
            assets[candy].Data = Encoding.UTF8.GetBytes(recipes.ToString());
        }
        const string ef = "expandedfoods:";
        var saladCodes = Read("efmealsmodule:recipes/mixing/salad.json").SelectTokens("$..validStacks[*].code").Values<string>().ToArray();
        Check(!saladCodes.Contains(ef + "cookedchoppedvegetable-fennel") && !saladCodes.Contains(ef + "cookedchoppedvegetable-pickledfennel") && saladCodes.Contains(ef + "cookedchoppedvegetable-fennel-*") && saladCodes.Contains(ef + "cookedchoppedvegetable-pickledfennel-*"), "Meals cooked fennel references include bake-state axis like pastacold");
        Check(HasState(ef + "itemtypes/food/mixing/hardtack.json", "type", "pumpkin"), "EF pumpkin hardtack counterpart");
        Check(HasState(ef + "itemtypes/food/roastedgrain.json", "type", "pumpkin"), "EF pumpkin roastedgrain counterpart");
        Check(HasState("fromgoldencombs:itemtypes/langstrothparts/langstrothside.json", "primary", "veryaged"), "FGC veryaged counterpart");
        Check((string)Read(ef + "itemtypes/food/roastedgrain.json")["textureByType"]?["*-pumpkin"]?["base"] == "game:block/food/grain/pumpkin-pile", "pumpkin uses existing AoG/CoreOfArts texture, not missing EF pile");
        Check((string)Read("fromgoldencombs:itemtypes/langstrothparts/langstrothside.json")["texturesByType"]?["*-veryaged"]?["primary"]?["base"] == "game:block/wood/planks/veryaged", "FGC veryaged native texture has no numeric suffix");
        var tea = Read("simpletea:recipes/cooking/tea.json");
        var codes = tea.SelectTokens("$..validStacks[*].code").Values<string>().ToArray();
        Check(!codes.Contains("game:flower-ghostpipe-free") && new[] {"white", "pink", "red"}.All(c => codes.Contains("game:flower-ghostpipe" + c + "-free")), "SimpleTea three native ghostpipe colors");
        var compote = Read("efmealsmodule:recipes/cooking/compote.json");
        var badFruit = new[] {"saguaro", "gooseberry", "whitecurrant", "redcurrant", "blackcurrant"};
        Check(!compote.SelectTokens("$..validStacks[*].code").Values<string>().Any(c => badFruit.Any(f => c == "game:ciderportion-" + f)), "Meals compote fruit cider semantic references");
        var acorn = Read(ef + "recipes/kneading/acorns/acornbreadedvegetablesyrup.json");
        Check(acorn.Children<JObject>().All(r => (string)r["enabled"] == "False" || (string)r["enabled"] == "false"), "only orphan acorn syrup recipes gated with provider absent");
        foreach (string family in new[] {"winereduction", "syrupglaze"})
        {
            var recipes = new JArray(assets.Keys.Where(k => k.StartsWith("saucealot:") && k.EndsWith("recipes/simmering/" + family + ".json")).SelectMany(k => Read(k).Children<JObject>()).Select(r => r.DeepClone()));
            var validOutput = VariantStates("saucealot:itemtypes/liquid/" + family + ".json");
            var ingredients = recipes.SelectTokens("$..ingredients[*]").OfType<JObject>().Where(i => (string)i["name"] == (family == "winereduction" ? "fruit" : "type")).ToArray();
            Check(ingredients.Length > 0 && ingredients.All(i => i["allowedVariants"] is JArray allowed && allowed.Count > 0 && allowed.Values<string>().All(validOutput.Contains)), "Saucealot " + family + " supported named expansion whitelist");
            Check(ingredients.Where(i => ((string)i["code"]).StartsWith("game:ciderportion-")).All(i => i["allowedVariants"] is JArray allowed && !allowed.Values<string>().Intersect(badFruit).Any()), "Saucealot " + family + " no nonexistent native cider");
            // Execute the bundled ACA mapper against explicit boundary probes, not a fake mapper.
            // This proves AllowedVariants works where the original SkipVariants did not.
            var probes = validOutput.Concat(badFruit).Concat(new[] {"rye", "spelt", "amaranth", "rice", "cassava", "guava", "kumquat", "cactusfruit", "plumnatal", "mead", "potentmead", "syrupmead"}).Distinct().ToArray();
            var prefixes = ingredients.Select(i => ((string)i["code"]).TrimEnd('*')).Distinct();
            var items = prefixes.SelectMany(prefix => probes.Select(state => new Item { Code = new AssetLocation(prefix + state) })).ToList();
            var world = RecipesProxy.Make<IWorldAccessor>((m, a) => m.Name == "get_Items" ? (m.ReturnType.IsArray ? items.ToArray() : items) : m.Name == "get_Blocks" ? new List<Block>() : Default(m.ReturnType));
            bool nativeValid = true;
            int nativeExpansions = 0;
            foreach (JObject recipe in recipes)
            {
                var native = recipe.ToObject<ACulinaryArtillery.SimmerRecipe>();
                var mapping = native.GetNameToCodeMapping(world);
                foreach (var values in mapping.Values)
                    foreach (string value in values)
                    {
                        nativeExpansions++;
                        if (!validOutput.Contains(value)) nativeValid = false;
                    }
            }
            Check(nativeValid && nativeExpansions > 30, "bundled ACA native " + family + " mapper excludes unsupported boundary probes (" + nativeExpansions + " expansions)");
        }
        Preservation(before);
        // Changes must not delete any recipe or alter unrelated assets.
        foreach (var pair in assets.Where(p => !before[p.Key].SequenceEqual(p.Value.Data)))
        {
            var old = JToken.Parse(Encoding.UTF8.GetString(before[pair.Key]));
            var now = Read(pair.Key);
            if (pair.Key.Contains("recipes/")) Check(old.Type == now.Type && (old is not JArray || old.Count() == now.Count()), "recipe count preserved " + pair.Key);
        }
        if (!baseline)
        {
            var owned = new HashSet<string>(new[] {
                ef + "itemtypes/food/mixing/hardtack.json", ef + "itemtypes/food/roastedgrain.json", ef + "recipes/kneading/candy.json",
                "fromgoldencombs:itemtypes/langstrothparts/langstrothside.json",
                "efmealsmodule:recipes/mixing/salad.json", "efmealsmodule:recipes/cooking/compote.json",
                "simpletea:recipes/cooking/tea.json", ef + "recipes/kneading/acorns/acornbreadedvegetablesyrup.json",
                "saucealot:recipes/simmering/winereduction.json",
                "saucealot:compatibility/expandedfoods/recipes/simmering/winereduction.json",
                "saucealot:compatibility/expandedfoods/recipes/simmering/syrupglaze.json"
            });
            Check(assets.All(p => p.Value.Data.SequenceEqual(before[p.Key]) || owned.Contains(p.Key)), "unrelated asset bytes unchanged");
            var once = assets.ToDictionary(p => p.Key, p => p.Value.Data.ToArray());
            Apply(Api(false));
            Check(assets.All(p => p.Value.Data.SequenceEqual(once[p.Key])), "idempotent Apply bytes");
            // Restore original optional recipes: provider present must not gate them.
            const string optional = ef + "recipes/kneading/acorns/acornbreadedvegetablesyrup.json";
            assets[optional].Data = before[optional];
            Apply(Api(true));
            Check(assets[optional].Data.SequenceEqual(before[optional]), "acorns present leaves optional recipes enabled");
            assets = new Dictionary<string, IAsset>();
            Apply(Api(false));
            Check(assets.Count == 0, "all owners absent is a safe no-op");
        }
        Console.WriteLine($"{checks - failures}/{checks} checks passed; failures={failures}; baseline={baseline}");
        return failures == 0 ? 0 : 1;
    }
}
