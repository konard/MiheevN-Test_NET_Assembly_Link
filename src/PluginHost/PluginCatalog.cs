namespace TestNetAssemblyLink.PluginHost;

public sealed class PluginCatalog : IDisposable
{
    private readonly IPluginPackageSource _packageSource;
    private readonly InMemoryPluginLoader _loader;
    private readonly object _publicationLock = new();
    private IReadOnlyList<LoadedPlugin> _loadedPlugins = Array.Empty<LoadedPlugin>();
    private bool _isDisposed;

    public PluginCatalog(IPluginPackageSource packageSource, InMemoryPluginLoader loader)
    {
        _packageSource = packageSource;
        _loader = loader;
    }

    public IReadOnlyList<LoadedPlugin> LoadedPlugins => Volatile.Read(ref _loadedPlugins);

    public async Task<IReadOnlyList<LoadedPlugin>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        var packages = await _packageSource.DownloadPackagesAsync(cancellationToken).ConfigureAwait(false);
        var replacements = new List<LoadedPlugin>();

        try
        {
            foreach (var package in packages)
            {
                replacements.Add(await _loader.LoadAsync(package, cancellationToken).ConfigureAwait(false));
            }

            EnsureUniquePluginIds(replacements);
        }
        catch
        {
            DisposeAll(replacements, throwOnError: false);
            throw;
        }

        IReadOnlyList<LoadedPlugin> previousPlugins;
        try
        {
            lock (_publicationLock)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                previousPlugins = _loadedPlugins;
                Volatile.Write(ref _loadedPlugins, Array.AsReadOnly(replacements.ToArray()));
            }
        }
        catch
        {
            DisposeAll(replacements, throwOnError: false);
            throw;
        }

        DisposeAll(previousPlugins, throwOnError: true);
        return LoadedPlugins;
    }

    public async Task<LoadedPlugin> LoadOrReplaceAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);

        var package = await _packageSource.DownloadPackageAsync(packageId, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Пакет `{packageId}` не найден в локальном feed.");
        var replacement = await _loader.LoadAsync(package, cancellationToken).ConfigureAwait(false);
        LoadedPlugin? previousPlugin = null;

        try
        {
            lock (_publicationLock)
            {
                ObjectDisposedException.ThrowIf(_isDisposed, this);
                var updatedPlugins = _loadedPlugins.ToList();
                var index = updatedPlugins.FindIndex(plugin =>
                    string.Equals(plugin.PluginId, replacement.PluginId, StringComparison.OrdinalIgnoreCase));

                if (index >= 0)
                {
                    previousPlugin = updatedPlugins[index];
                    updatedPlugins[index] = replacement;
                }
                else
                {
                    updatedPlugins.Add(replacement);
                }

                EnsureUniquePluginIds(updatedPlugins);
                Volatile.Write(ref _loadedPlugins, Array.AsReadOnly(updatedPlugins.ToArray()));
            }
        }
        catch
        {
            DisposeAll([replacement], throwOnError: false);
            throw;
        }

        previousPlugin?.Dispose();
        return replacement;
    }

    public bool Unload(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        LoadedPlugin? plugin;

        lock (_publicationLock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            var updatedPlugins = _loadedPlugins.ToList();
            var index = updatedPlugins.FindIndex(candidate =>
                string.Equals(candidate.PluginId, pluginId, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            plugin = updatedPlugins[index];
            updatedPlugins.RemoveAt(index);
            Volatile.Write(ref _loadedPlugins, Array.AsReadOnly(updatedPlugins.ToArray()));
        }

        plugin.Dispose();
        return true;
    }

    public void UnloadAll()
    {
        ThrowIfDisposed();
        UnloadAllCore();
    }

    public void Dispose()
    {
        lock (_publicationLock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        UnloadAllCore();
    }

    private void UnloadAllCore()
    {
        IReadOnlyList<LoadedPlugin> plugins;
        lock (_publicationLock)
        {
            plugins = _loadedPlugins;
            Volatile.Write(ref _loadedPlugins, Array.Empty<LoadedPlugin>());
        }

        DisposeAll(plugins, throwOnError: true);
    }

    private void ThrowIfDisposed()
    {
        lock (_publicationLock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
        }
    }

    private static void EnsureUniquePluginIds(IReadOnlyList<LoadedPlugin> plugins)
    {
        var pluginIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in plugins)
        {
            if (string.IsNullOrWhiteSpace(plugin.PluginId))
            {
                throw new InvalidOperationException("Плагин вернул пустой идентификатор.");
            }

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
