using System.Reflection;
using System.Runtime.Loader;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

internal sealed class InMemoryPluginLoadContext : AssemblyLoadContext
{
    private static readonly string ContractsAssemblyName =
        typeof(IRealtimePlugin).Assembly.GetName().Name ?? string.Empty;

    public InMemoryPluginLoadContext(string pluginId)
        : base($"dynamic-plugin:{pluginId}", isCollectible: true)
    {
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name == ContractsAssemblyName)
        {
            return typeof(IRealtimePlugin).Assembly;
        }

        return null;
    }
}
