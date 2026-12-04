using System.Linq;
using Vintagestory.API.Common;
namespace Pszczoly112Compat;

// 1.22.7 loads all enabled assemblies before ascending StartPre callbacks.
// Discover only this loader's enabled systems, not stale AppDomain assemblies.
public sealed class PszczolyLifecycleRepairs : ModSystem
{
    private LifecycleRepairs repairs;
    private bool released;
    public override double ExecuteOrder() => double.MinValue;
    public override void StartPre(ICoreAPI api)
    {
        if (repairs != null || released) return;
        repairs = new LifecycleRepairs(message =>
        {
            if (message.Contains("REFUSED")) api.Logger.Error(message);
            else api.Logger.Notification(message);
        });
        repairs.Install(api.ModLoader.Systems.Select(system => system.GetType().Assembly).Distinct(), api.Side == EnumAppSide.Client);
    }
    // Native Dispose traverses forward. The late system, not this early callback,
    // releases the lease after provider Dispose. Other sides retain their leases.
    internal void Release()
    {
        if (released) return;
        released = true;
        repairs?.Dispose();
        repairs = null;
    }
}

public sealed class PszczolyLifecycleCleanup : ModSystem
{
    private PszczolyLifecycleRepairs owner;
    public override double ExecuteOrder() => double.MaxValue;
    public override void StartPre(ICoreAPI api)
    {
        owner ??= api.ModLoader.GetModSystem<PszczolyLifecycleRepairs>();
        if (owner == null) throw new System.InvalidOperationException("Lifecycle cleanup cannot find its early installer");
    }
    public override void Dispose()
    {
        owner?.Release();
        owner = null;
    }
}

// Native ModCompatibilityUtil remaps optional folders at .04; JsonPatchesLib
// applies at .049 and the native patch loader at .05. Repair definitions between them.
public sealed class PszczolyPatchContracts : ModSystem
{
    public override double ExecuteOrder() => 0.048;
    public override void AssetsLoaded(ICoreAPI api) => ContractsRepair.BeforePatches(api);
}

// All provider assets and patches are now composed, but native collectible/entity
// variant construction has not started (ModRegistryObjectTypeLoader runs at .2).
public sealed class PszczolyRegistryContracts : ModSystem
{
    public override double ExecuteOrder() => 0.19;
    public override void AssetsLoaded(ICoreAPI api)
    {
        ContractsRepair.BeforeRegistries(api);
        RecipesRepair.Apply(api);
        VisualRepair.Apply(api);
    }
}
