namespace TestNetAssemblyLink.PluginHost;

public sealed class PluginCatalog : IDisposable
{
    private readonly IPluginPackageSource _packageSource;
    private readonly InMemoryPluginLoader _loader;
    private readonly List<LoadedPlugin> _loadedPlugins = [];
    private bool _isDisposed;

    public PluginCatalog(IPluginPackageSource packageSource, InMemoryPluginLoader loader)
    {
        _packageSource = packageSource;
        _loader = loader;
    }

    public IReadOnlyList<LoadedPlugin> LoadedPlugins => _loadedPlugins.AsReadOnly();

    public async Task<IReadOnlyList<LoadedPlugin>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        var packages = await _packageSource.DownloadPackagesAsync(cancellationToken);
        var replacements = new List<LoadedPlugin>();

        try
        {
            foreach (var package in packages)
            {
                replacements.Add(_loader.Load(package));
            }

            EnsureUniquePluginIds(replacements);
        }
        catch
        {
            DisposeAll(replacements, throwOnError: false);
            throw;
        }

        var previousPlugins = _loadedPlugins.ToArray();
        _loadedPlugins.Clear();
        _loadedPlugins.AddRange(replacements);
        DisposeAll(previousPlugins, throwOnError: true);

        return LoadedPlugins;
    }

    public bool Unload(string pluginId)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);

        var index = _loadedPlugins.FindIndex(plugin =>
            string.Equals(plugin.PluginId, pluginId, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            return false;
        }

        var plugin = _loadedPlugins[index];
        _loadedPlugins.RemoveAt(index);
        plugin.Dispose();
        return true;
    }

    public void UnloadAll()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        UnloadAllCore();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        UnloadAllCore();
    }

    private void UnloadAllCore()
    {
        var plugins = _loadedPlugins.ToArray();
        _loadedPlugins.Clear();
        DisposeAll(plugins, throwOnError: true);
    }

    private static void EnsureUniquePluginIds(IReadOnlyList<LoadedPlugin> plugins)
    {
        var pluginIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in plugins)
        {
            if (!pluginIds.Add(plugin.PluginId))
            {
                throw new InvalidOperationException($"Источник вернул несколько плагинов с идентификатором `{plugin.PluginId}`.");
            }
        }
    }

    private static void DisposeAll(IEnumerable<LoadedPlugin> plugins, bool throwOnError)
    {
        List<Exception>? exceptions = null;
        foreach (var plugin in plugins)
        {
            try
            {
                plugin.Dispose();
            }
            catch (Exception exception)
            {
                exceptions ??= [];
                exceptions.Add(exception);
            }
        }

        if (throwOnError && exceptions is not null)
        {
            throw new AggregateException("Один или несколько плагинов завершились с ошибкой при выгрузке.", exceptions);
        }
    }
}
