namespace TestNetAssemblyLink.PluginHost;

public sealed class PluginCatalog : IDisposable
{
    private readonly IPluginPackageSource _packageSource;
    private readonly InMemoryPluginLoader _loader;
    private readonly List<LoadedPlugin> _loadedPlugins = [];

    public PluginCatalog(IPluginPackageSource packageSource, InMemoryPluginLoader loader)
    {
        _packageSource = packageSource;
        _loader = loader;
    }

    public IReadOnlyList<LoadedPlugin> LoadedPlugins => _loadedPlugins.AsReadOnly();

    public async Task<IReadOnlyList<LoadedPlugin>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        Clear();

        var packages = await _packageSource.DownloadPackagesAsync(cancellationToken);
        foreach (var package in packages)
        {
            _loadedPlugins.Add(_loader.Load(package));
        }

        return LoadedPlugins;
    }

    public void Dispose()
    {
        Clear();
    }

    private void Clear()
    {
        foreach (var plugin in _loadedPlugins)
        {
            plugin.Dispose();
        }

        _loadedPlugins.Clear();
    }
}
