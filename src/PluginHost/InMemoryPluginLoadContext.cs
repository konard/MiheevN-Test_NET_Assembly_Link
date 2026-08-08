using System.Reflection;
using System.Runtime.Loader;

namespace TestNetAssemblyLink.PluginHost;

internal sealed class InMemoryPluginLoadContext : AssemblyLoadContext
{
    private readonly IReadOnlyDictionary<string, Assembly> _sharedAssemblies;
    private readonly IReadOnlyDictionary<string, byte[]> _privateAssemblies;

    public InMemoryPluginLoadContext(
        string pluginId,
        IReadOnlyDictionary<string, Assembly> sharedAssemblies,
        IReadOnlyDictionary<string, byte[]> privateAssemblies)
        : base($"dynamic-plugin:{pluginId}", isCollectible: true)
    {
        _sharedAssemblies = sharedAssemblies;
        _privateAssemblies = privateAssemblies;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name is null)
        {
            return null;
        }

        if (_sharedAssemblies.TryGetValue(assemblyName.Name, out var sharedAssembly))
        {
            return sharedAssembly;
        }

        if (_privateAssemblies.TryGetValue(assemblyName.Name, out var assemblyBytes))
        {
            using var assemblyStream = new MemoryStream(assemblyBytes, writable: false);
            return LoadFromStream(assemblyStream);
        }

        return null;
    }
}
