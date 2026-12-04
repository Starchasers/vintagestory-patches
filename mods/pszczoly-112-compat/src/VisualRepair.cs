using System;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;

namespace Pszczoly112Compat;

/// <summary>Exact-pack asset repairs; call after native JSON patches, before registry/shape loading.</summary>
public static class VisualRepair
{
    public static void Apply(ICoreAPI api)
    {
        // These are namespace corrections, not substitute artwork. Every destination is
        // evidenced by the exact pack/client filename inventory and checked again at runtime.
        foreach (string asset in new[] {
            "heraldrybanners:shapes/item/banner-normal.json", "heraldrybanners:shapes/item/banner-detailed.json",
            "capes:shapes/item/cape-normal.json" })
            Rewrite(api, asset, root => ShapeTexture(api, root, "pattern",
                "block/cloth/linen/blue", "game:block/cloth/linen/blue"));
        Rewrite(api, "heraldry:shapes/block/heraldryworkbench.json", root =>
            ShapeTexture(api, root, "oak1", "block/wood/planks/oak1", "game:block/wood/planks/oak1") |
            ShapeTexture(api, root, "oak", "block/wood/debarked/oak", "game:block/wood/debarked/oak"));
        foreach (string shape in new[] { "banner-ground1x3", "banner-wall2", "flag-ground1x4" })
            Rewrite(api, "heraldrybanners:shapes/block/pole/" + shape + ".json", root =>
                ShapeTexture(api, root, "aged", "block/wood/bark/aged", "game:block/wood/bark/aged") |
                ShapeTexture(api, root, "oak2", "block/wood/debarked/oak", "game:block/wood/debarked/oak"));

        Rewrite(api, "saucealot:shapes/item/food/meat/red.json", root =>
            ShapeTexture(api, root, "meat", "item/food/meat/raw", "saucealot:item/food/bbqmeat/raw"));
        Rewrite(api, "saucealot:shapes/item/food/meat/primemeat.json", root =>
            ShapeTexture(api, root, "raw", "item/food/rawprimemeat", "butchering:item/food/rawprimemeat"));
        Rewrite(api, "saucealot:shapes/item/food/meat/bushmeat-nugget.json", root =>
            ShapeTexture(api, root, "raw", "item/food/grain/breading/flax-raw",
                "expandedfoods:item/food/grain/breading/flax-raw"));

        // Keep the entire prose and link targets; only correct this known crossed closing pair.
        Rewrite(api, "fromgoldencombs:lang/en.json", root =>
        {
            const string key = "fromgoldencombs:langstrothguide-text";
            const string before = "inventory slot!</i></strong>";
            const string after = "inventory slot!</strong></i>";
            string text = (string)root[key];
            if (text == null || !text.Contains("<i><strong>Be aware that") || !text.Contains(before)) return false;
            root[key] = text.Replace(before, after);
            return true;
        });

        Rewrite(api, "equusdestrier:shapes/entity/destrier/horsejuvenile.json", root =>
            ShapeTexture(api, root, "skin",
                "D:/VSModding/REPOS/CODING/equusdestrier/equusdestrier/assets/equusdestrier/textures/entity/destrier/destrier-dapplegrey",
                "equusdestrier:entity/destrier/destrier-dapplegrey"));

        // Deliberately unresolved: do not hide missing shapes, invent a compote/alum/earthy
        // texture, drop trough overlays, or pick one of conflicting thunderlord animations.
        // Full evidence and remaining blockers: audit/visual-current-report.md.
    }

    private static bool TextureExists(ICoreAPI api, string code)
    {
        AssetLocation location = new AssetLocation(code);
        location.Path = "textures/" + location.Path + ".png";
        return api.Assets.TryGet(location, false) != null;
    }

    private static bool ShapeTexture(ICoreAPI api, JObject root, string slot, string old, string replacement)
    {
        if ((string)root["textures"]?[slot] != old || !TextureExists(api, replacement)) return false;
        root["textures"][slot] = replacement;
        return true;
    }

    private static void Rewrite(ICoreAPI api, string location, System.Func<JObject, bool> repair)
    {
        IAsset asset = api.Assets.TryGet(new AssetLocation(location), false);
        if (asset == null) return;
        JObject root;
        try { root = JObject.Parse(asset.ToText()); }
        catch (JsonException error)
        {
            api.Logger.Warning("[pszczoly112compat] Visual asset {0} not rewritten: {1}", location, error.Message);
            return;
        }
        if (!repair(root)) return;
        asset.Data = Encoding.UTF8.GetBytes(root.ToString(Formatting.Indented));
        api.Logger.Notification("[pszczoly112compat] Repaired visual references in {0}", location);
    }
}
