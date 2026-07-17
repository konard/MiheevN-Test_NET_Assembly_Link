using System.Runtime.Loader;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

public sealed class LoadedPlugin : IDisposable
{
    private AssemblyLoadContext? _loadContext;
    private IRealtimePlugin? _instance;
    private IPluginUiModule? _uiModule;

    public LoadedPlugin(
        PluginPackage package,
        IRealtimePlugin instance,
        IPluginUiModule uiModule,
        string assemblyName,
        AssemblyLoadContext loadContext)
    {
        Package = package;
        AssemblyName = assemblyName;
        PluginId = instance.Id;
        _instance = instance;
        _uiModule = uiModule;
        _loadContext = loadContext;
    }

    public PluginPackage Package { get; }

    public string PluginId { get; }

    public IRealtimePlugin Instance =>
        Volatile.Read(ref _instance) ?? throw new ObjectDisposedException(nameof(LoadedPlugin));

    public IPluginUiModule UiModule =>
        Volatile.Read(ref _uiModule) ?? throw new ObjectDisposedException(nameof(LoadedPlugin));

    public string AssemblyName { get; }

    public bool IsDisposed => Volatile.Read(ref _loadContext) is null;

    public UiSurface Render() => UiModule.Render();

    public void Dispose()
    {
        var uiModule = Interlocked.Exchange(ref _uiModule, null);
        var instance = Interlocked.Exchange(ref _instance, null);
        var loadContext = Interlocked.Exchange(ref _loadContext, null);

        if (loadContext is null)
        {
            return;
        }

        try
        {
            (uiModule as IDisposable)?.Dispose();
        }
        finally
        {
            try
            {
                if (!ReferenceEquals(instance, uiModule))
                {
                    (instance as IDisposable)?.Dispose();
                }
            }
            finally
            {
                loadContext.Unload();
            }
        }
    }
}
