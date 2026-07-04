using System.Runtime.Loader;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

public sealed class LoadedPlugin : IDisposable
{
    private readonly AssemblyLoadContext _loadContext;

    public LoadedPlugin(
        PluginPackage package,
        IRealtimePlugin instance,
        IPluginUiModule uiModule,
        string assemblyName,
        AssemblyLoadContext loadContext)
    {
        Package = package;
        Instance = instance;
        UiModule = uiModule;
        AssemblyName = assemblyName;
        _loadContext = loadContext;
    }

    public PluginPackage Package { get; }

    public IRealtimePlugin Instance { get; }

    public IPluginUiModule UiModule { get; }

    public string AssemblyName { get; }

    public UiSurface Render() => UiModule.Render();

    public void Dispose()
    {
        _loadContext.Unload();
    }
}
