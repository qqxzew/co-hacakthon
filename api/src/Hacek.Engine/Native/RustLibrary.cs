using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Hacek.Engine.Native;

/// <summary>
/// The loaded <c>libhacek_engine</c> (engine/, C ABI v1, see engine/README.md § C ABI): unmanaged function pointers
/// resolved once per library path. A library that is missing, has the wrong ABI version or lacks a symbol yields
/// null, never an exception, so the caller falls back to the managed engine. The handle is never freed (one per
/// process). All entry points are cdecl, take caller-owned blittable arrays and never retain them.
/// </summary>
internal sealed unsafe class RustLibrary
{
    public const string LibraryName = "hacek_engine";
    public const uint ExpectedAbiVersion = 1;

    public const int Ok = 0;
    public const int ErrNull = -1;
    public const int ErrArg = -2;
    public const int ErrPanic = -99;

    public const int PolicyThompson = 0;
    public const int PolicyRule = 2;

    /// <summary>Max last-picks length accepted by hacek_pick / hacek_rule_pick (only the tail matters).</summary>
    public const int MaxLast = 64;

    private static readonly ConcurrentDictionary<string, Lazy<(RustLibrary? Library, string? Failure)>> Cache = new();

    public delegate* unmanaged[Cdecl]<uint> AbiVersion { get; private init; }
    public delegate* unmanaged[Cdecl]<ulong, ulong*, int> Seed { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, byte*, int, int, double, int> Update { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, int, ulong*, double*, int> Sample { get; private init; }
    public delegate* unmanaged[Cdecl]<byte*, double*, int*, int, int, int> Pick { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, byte*, double*, int*, int, int> RulePick { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, double*, int> PosteriorMean { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, int> Level { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, int*, int*, int> MainArm { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, byte*, int, double*, int> ClassMean { get; private init; }

    // LEAN (optional: a library without these exports still loads; LEAN then runs managed)
    public delegate* unmanaged[Cdecl]<double*, double*, double*, int, int, uint, int, double, int> LeanUpdate { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, uint, double*, int> LeanMeans { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, uint, byte*, int*, int, int> LeanPick { get; private init; }
    public delegate* unmanaged[Cdecl]<double*, double*, double*, int, uint, int> LeanLevel { get; private init; }

    public bool HasLean => LeanUpdate != null && LeanMeans != null && LeanPick != null && LeanLevel != null;

    /// <summary>Loads the library from <paramref name="path"/>, or by name (libhacek_engine.so next to Hacek.Engine.dll,
    /// then the OS search path) when null. Cached per path; <paramref name="failure"/> is a fixed, data-free reason.</summary>
    public static RustLibrary? TryLoad(string? path, out string? failure)
    {
        var key = string.IsNullOrWhiteSpace(path) ? "" : Path.GetFullPath(path);
        var (library, reason) = Cache.GetOrAdd(key, k => new Lazy<(RustLibrary?, string?)>(() => Load(k))).Value;
        failure = reason;
        return library;
    }

    private static (RustLibrary?, string?) Load(string path)
    {
        IntPtr handle;
        if (path.Length == 0)
        {
            if (!NativeLibrary.TryLoad(LibraryName, typeof(RustLibrary).Assembly, null, out handle))
                return (null, "library not found");
        }
        else if (!File.Exists(path) || !NativeLibrary.TryLoad(path, out handle))
        {
            return (null, "library not found");
        }

        try
        {
            var abi = (delegate* unmanaged[Cdecl]<uint>)Export(handle, "hacek_abi_version");
            if (abi == null)
                return Fail(handle, "missing symbol hacek_abi_version");
            var version = abi();
            if (version != ExpectedAbiVersion)
                return Fail(handle, $"ABI version {version}, expected {ExpectedAbiVersion}");

            var lib = new RustLibrary
            {
                AbiVersion = abi,
                Seed = (delegate* unmanaged[Cdecl]<ulong, ulong*, int>)Export(handle, "hacek_seed"),
                Update = (delegate* unmanaged[Cdecl]<double*, double*, byte*, int, int, double, int>)Export(handle, "hacek_update"),
                Sample = (delegate* unmanaged[Cdecl]<double*, double*, double*, int, ulong*, double*, int>)Export(handle, "hacek_sample"),
                Pick = (delegate* unmanaged[Cdecl]<byte*, double*, int*, int, int, int>)Export(handle, "hacek_pick"),
                RulePick = (delegate* unmanaged[Cdecl]<double*, double*, byte*, double*, int*, int, int>)Export(handle, "hacek_rule_pick"),
                PosteriorMean = (delegate* unmanaged[Cdecl]<double*, double*, double*, double*, int>)Export(handle, "hacek_posterior_mean"),
                Level = (delegate* unmanaged[Cdecl]<double*, double*, double*, int>)Export(handle, "hacek_level"),
                MainArm = (delegate* unmanaged[Cdecl]<double*, double*, double*, int*, int*, int>)Export(handle, "hacek_main_arm"),
                ClassMean = (delegate* unmanaged[Cdecl]<double*, double*, byte*, int, double*, int>)Export(handle, "hacek_class_mean"),
                LeanUpdate = (delegate* unmanaged[Cdecl]<double*, double*, double*, int, int, uint, int, double, int>)Export(handle, "hacek_lean_update"),
                LeanMeans = (delegate* unmanaged[Cdecl]<double*, double*, double*, uint, double*, int>)Export(handle, "hacek_lean_means"),
                LeanPick = (delegate* unmanaged[Cdecl]<double*, double*, double*, uint, byte*, int*, int, int>)Export(handle, "hacek_lean_pick"),
                LeanLevel = (delegate* unmanaged[Cdecl]<double*, double*, double*, int, uint, int>)Export(handle, "hacek_lean_level"),
            };
            if (lib.Seed == null || lib.Update == null || lib.Sample == null || lib.Pick == null || lib.RulePick == null
                || lib.PosteriorMean == null || lib.Level == null || lib.MainArm == null || lib.ClassMean == null)
                return Fail(handle, "missing symbol");
            return (lib, null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Fail(handle, $"load error ({ex.GetType().Name})");
        }
    }

    private static void* Export(IntPtr handle, string name) =>
        NativeLibrary.TryGetExport(handle, name, out var address) ? (void*)address : null;

    private static (RustLibrary?, string?) Fail(IntPtr handle, string reason)
    {
        NativeLibrary.Free(handle);
        return (null, reason);
    }
}
