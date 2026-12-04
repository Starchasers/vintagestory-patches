using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Util;

namespace Pszczoly112Compat;

/// <summary>Review-gated exact-pack lifecycle addon. Install before provider Start phases.</summary>
public sealed class LifecycleRepairs : IDisposable
{
    public const string Owner = "pszczoly112compat.lifecycle";
    public const string CaveHash = "530eb1bb1cf85ceaf3e71182bf24f2a36d7d2f3c70ad4ca2285dcc3e54755d1f";
    public const string CommercialHash = "eec6395c349976923a80a88f56bf49e0fff1e8238f65f7b37fbe9b0ffc44f64e";
    public const string ApiHash = "034283e7e9d98eae45ee63005576fd89badc3c995b531cc4c3fe46f3eb2d3296";
    // Native singleplayer has two loaders in one process. Lease each exact source
    // method, not just the owner string: either side may finish teardown first.
    private static readonly object leaseLock = new object();
    private static readonly Dictionary<MethodBase, int> leases = new Dictionary<MethodBase, int>();
    private readonly Harmony harmony = new Harmony(Owner);
    private readonly Action<string> diagnostic;
    private bool installed;
    private bool disposed;
    private readonly List<MethodBase> ownedTargets = new List<MethodBase>();

    public LifecycleRepairs(Action<string> diagnostic)
    {
        this.diagnostic = diagnostic ?? throw new ArgumentNullException(nameof(diagnostic));
    }

    // No provider references. Optional absence is normal, including dedicated servers.
    public int Install(IEnumerable<Assembly> loaded, bool includeClient = true)
    {
        if (disposed) throw new ObjectDisposedException(nameof(LifecycleRepairs));
        if (installed) throw new InvalidOperationException("Lifecycle repairs already installed");
        installed = true;
        if (!AcceptAssembly(typeof(ModSystem).Assembly, "VintagestoryAPI", ApiHash, diagnostic)) return 0;
        var assemblies = loaded.ToArray();
        int count = 0;
        if (includeClient) count += InstallOne(assemblies, "CaveSymphony", CaveHash, "CaveSymphony.Client.CaveSymphonyClient", "StartClientSide", new[] { typeof(ICoreClientAPI) }, nameof(RemoveDuplicateClientChannel), true);
        count += InstallOne(assemblies, "Commercially", CommercialHash, "Commercially.Common.ModSystems.CommerciallyModSystem", "Dispose", Type.EmptyTypes, nameof(CommercialDisposePrefix), false);
        return count;
    }

    private int InstallOne(Assembly[] loaded, string name, string hash, string type, string method, Type[] args, string patch, bool transpiler)
    {
        var matches = loaded.Where(a => a.GetName().Name == name).Distinct().ToArray();
        if (matches.Length == 0) return 0;
        if (matches.Length != 1)
        {
            diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: expected one loaded provider, found {matches.Length}; no patch installed");
            return 0;
        }
        if (!AcceptAssembly(matches[0], name, hash, diagnostic)) return 0;
        MethodInfo target = matches[0].GetType(type, false)?.GetMethod(method, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, args, null);
        if (target == null || target.ReturnType != typeof(void))
        {
            diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: exact target signature absent; no patch installed");
            return 0;
        }
        lock (leaseLock)
        {
            if (leases.TryGetValue(target, out int users))
            {
                leases[target] = users + 1;
                ownedTargets.Add(target);
                return 0; // Shared exact assembly: lease, never duplicate the Harmony patch.
            }
            if (Harmony.GetPatchInfo(target)?.Owners.Contains(Owner) == true)
            {
                diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: untracked lifecycle owner already installed; no patch installed");
                return 0;
            }
            var hook = new HarmonyMethod(typeof(LifecycleRepairs), patch);
            // IL mismatch is a visible patch failure, never suppression or a guessed fallback.
            if (transpiler) harmony.Patch(target, transpiler: hook);
            else harmony.Patch(target, prefix: hook);
            leases.Add(target, 1);
            ownedTargets.Add(target);
        }
        diagnostic($"[pszczoly112compat.lifecycle] Installed {Owner} on {type}.{method}, SHA256 {hash}");
        return 1;
    }

    internal static bool AcceptAssembly(Assembly assembly, string name, string expected, Action<string> diagnostic)
    {
        if (assembly.IsDynamic || assembly.GetName().Name != name || string.IsNullOrEmpty(assembly.Location))
        {
            diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: wrong provider identity or no on-disk assembly; no patch installed");
            return false;
        }
        string actual;
        try
        {
            using var stream = File.OpenRead(assembly.Location);
            actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch (IOException error)
        {
            diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: cannot hash provider ({error.Message}); no patch installed");
            return false;
        }
        catch (UnauthorizedAccessException error)
        {
            diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: cannot read provider ({error.Message}); no patch installed");
            return false;
        }
        if (actual == expected) return true;
        diagnostic($"[pszczoly112compat.lifecycle] REFUSED {name}: SHA256 {actual}, expected {expected}; no patch installed");
        return false;
    }

    public static IEnumerable<CodeInstruction> RemoveDuplicateClientChannel(IEnumerable<CodeInstruction> source, MethodBase __originalMethod)
    {
        if (__originalMethod.DeclaringType?.FullName != "CaveSymphony.Client.CaveSymphonyClient" || __originalMethod.Name != "StartClientSide"
            || !AcceptAssembly(__originalMethod.Module.Assembly, "CaveSymphony", CaveHash, message => throw new InvalidOperationException(message)))
            throw new InvalidOperationException("REFUSED foreign CaveSymphony transpiler target");
        var il = source.ToList();
        bool IsCall(CodeInstruction x, string type, string name) => x.operand is MethodInfo m && m.DeclaringType?.FullName == type && m.Name == name;
        if (il.Count(x => IsCall(x, "Vintagestory.API.Client.IClientNetworkAPI", "RegisterChannel")) != 1
            || il.Count(x => IsCall(x, "CaveSymphony.Network.QuakeChannel", "GetOrCreate")) != 1)
            throw new InvalidOperationException("REFUSED unsupported CaveSymphony client registration count");
        int reg = il.FindIndex(x => IsCall(x, "Vintagestory.API.Client.IClientNetworkAPI", "RegisterChannel"));
        int shared = il.FindIndex(x => IsCall(x, "CaveSymphony.Network.QuakeChannel", "GetOrCreate"));
        int start = reg - 4, end = shared - 2;
        if (start < 0 || end <= start || end - start != 26 || end + 1 >= il.Count
            || il[start].opcode != OpCodes.Ldloc_0 || il[start + 1].opcode != OpCodes.Ldfld
            || !IsCall(il[start + 2], "Vintagestory.API.Client.ICoreClientAPI", "get_Network")
            || !Equals(il[start + 3].operand, "cavesymphony-quake")
            || il[end].opcode != OpCodes.Ldloc_0 || il[end + 1].opcode != OpCodes.Ldfld
            || !Equals(il[start + 1].operand, il[end + 1].operand)
            || !Equals(il[start + 20].operand, "[CaveSymphony] Directly registered channel: ")
            || !IsCall(il[start + 5], "Vintagestory.API.Client.IClientNetworkChannel", "RegisterMessageType")
            || !IsCall(il[start + 15], "Vintagestory.API.Client.IClientNetworkChannel", "SetMessageHandler")
            || !IsCall(il[start + 24], "Vintagestory.API.Common.ILogger", "Notification"))
            throw new InvalidOperationException("REFUSED unsupported CaveSymphony client IL boundaries");
        var removed = il.Skip(start).Take(end - start).ToArray();
        var labels = removed.SelectMany(x => x.labels).ToHashSet();
        bool TargetsRemoved(object operand) => operand is Label label && labels.Contains(label)
            || operand is Label[] targets && targets.Any(labels.Contains);
        if (removed.Any(x => x.blocks.Count != 0)
            || il.Take(start).Concat(il.Skip(end)).Any(x => TargetsRemoved(x.operand)))
            throw new InvalidOperationException("REFUSED CaveSymphony IL exception boundary or incoming branch");
        il.RemoveRange(start, end - start);
        return il;
    }

    // Harmony injects the EXACT _CoreClientApi field (three prefix + one field underscore).
    public static bool CommercialDisposePrefix(ICoreClientAPI ____CoreClientApi)
    {
        if (____CoreClientApi == null) return false;
        var meshes = ObjectCacheUtil.TryGet<Dictionary<string, MeshData>>(____CoreClientApi, "textureSwappableMeshes");
        ObjectCacheUtil.Delete(____CoreClientApi, "textureSwappableMeshes");
        if (meshes != null)
        {
            var owned = meshes.Values.Where(x => x != null).Distinct(ReferenceEqualityComparer.Instance).Cast<MeshData>().ToArray();
            meshes.Clear();
            foreach (var mesh in owned) mesh.Dispose();
        }
        // Exact pinned native ModSystem.Dispose is empty. No CommonLib change.
        return false;
    }

    public void Dispose()
    {
        if (disposed) return;
        lock (leaseLock)
        {
            foreach (var target in ownedTargets)
            {
                int users = leases[target];
                if (users > 1) leases[target] = users - 1;
                else
                {
                    harmony.Unpatch(target, HarmonyPatchType.All, Owner);
                    leases.Remove(target);
                }
            }
            ownedTargets.Clear();
            disposed = true;
        }
    }
}
