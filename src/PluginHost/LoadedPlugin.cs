using System.Runtime.Loader;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

public sealed class LoadedPlugin : IDisposable
{
    private AssemblyLoadContext? _loadContext;
    private IPlugin? _instance;
    private IPluginUiModule? _uiModule;

    public LoadedPlugin(
        PluginPackage package,
        IPlugin instance,
        IPluginUiModule? uiModule,
        string assemblyName,
        AssemblyLoadContext loadContext)
    {
        Package = package;
        AssemblyName = assemblyName;
        PluginId = instance.Id;
        DisplayName = instance.DisplayName;
        _instance = instance;
        _uiModule = uiModule;
        _loadContext = loadContext;
    }

    public PluginPackage Package { get; }

    public string PluginId { get; }

    public string DisplayName { get; }

    public IPlugin Instance =>
        Volatile.Read(ref _instance) ?? throw new ObjectDisposedException(nameof(LoadedPlugin));

    public IPluginUiModule? UiModule
    {
        get
        {
            _ = Instance;
            return Volatile.Read(ref _uiModule);
        }
    }

    public string AssemblyName { get; }

    public bool IsDisposed => Volatile.Read(ref _loadContext) is null;

    public bool HasUi => !IsDisposed && Volatile.Read(ref _uiModule) is not null;

    public UiSurface Render() =>
        UiModule?.Render()
        ?? throw new InvalidOperationException($"Плагин `{PluginId}` не предоставляет UI-модуль.");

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
