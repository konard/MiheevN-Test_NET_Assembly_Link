using System.Reflection;
using System.Runtime.Loader;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

public sealed class InMemoryPluginLoader
{
    private readonly IReadOnlyDictionary<string, Assembly> _sharedAssemblies;

    public InMemoryPluginLoader(IEnumerable<Assembly>? sharedAssemblies = null)
    {
        var assemblies = new[] { typeof(IPlugin).Assembly }
            .Concat(sharedAssemblies ?? Array.Empty<Assembly>())
            .Distinct()
            .ToArray();

        if (assemblies.Any(assembly =>
                !ReferenceEquals(AssemblyLoadContext.GetLoadContext(assembly), AssemblyLoadContext.Default)))
        {
            throw new ArgumentException(
                "Shared-сборки должны быть загружены в AssemblyLoadContext.Default.",
                nameof(sharedAssemblies));
        }

        _sharedAssemblies = assemblies.ToDictionary(
            assembly => assembly.GetName().Name
                ?? throw new ArgumentException("Shared-сборка должна иметь простое имя.", nameof(sharedAssemblies)),
            StringComparer.OrdinalIgnoreCase);
    }

    public Task<LoadedPlugin> LoadAsync(
        PluginPackage package,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(package);
        return Task.Run(() => LoadCoreAsync(package, cancellationToken), cancellationToken);
    }

    private async Task<LoadedPlugin> LoadCoreAsync(
        PluginPackage package,
        CancellationToken cancellationToken)
    {
        var privateAssemblies = package.PrivateAssemblies.ToDictionary(
            dependency => dependency.AssemblyName,
            dependency => dependency.AssemblyBytes,
            StringComparer.OrdinalIgnoreCase);
        var loadContext = new InMemoryPluginLoadContext(package.Id, _sharedAssemblies, privateAssemblies);
        IPlugin? plugin = null;
        IPluginUiModule? uiModule = null;

        try
        {
            using var assemblyStream = new MemoryStream(package.AssemblyBytes, writable: false);
            var assembly = loadContext.LoadFromStream(assemblyStream);
            var pluginType = FindPluginType(assembly);
            plugin = (IPlugin)Activator.CreateInstance(pluginType)!;
            await plugin.ConnectAsync(cancellationToken).ConfigureAwait(false);

            if (!plugin.IsReady)
            {
                throw new InvalidOperationException($"Плагин `{plugin.Id}` не подтвердил готовность после подключения.");
            }

            if (plugin is IRealtimePlugin uiPlugin)
            {
                uiModule = uiPlugin.CreateUiModule();
            }

            return new LoadedPlugin(
                package,
                plugin,
                uiModule,
                assembly.FullName ?? assembly.GetName().Name ?? package.Id,
                loadContext);
        }
        catch
        {
            DisposeIgnoringErrors(uiModule, plugin);
            loadContext.Unload();
            throw;
        }
    }

    private static Type FindPluginType(Assembly assembly)
    {
        var candidates = GetLoadableTypes(assembly)
            .Where(type =>
                typeof(IPlugin).IsAssignableFrom(type) &&
                type is { IsAbstract: false, IsInterface: false } &&
                type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

        return candidates.Length switch
        {
            1 => candidates[0],
            0 => throw new InvalidOperationException($"В сборке `{assembly.FullName}` не найден публичный плагин IPlugin."),
            _ => throw new InvalidOperationException($"В сборке `{assembly.FullName}` найдено несколько плагинов IPlugin.")
        };
    }

    private static void DisposeIgnoringErrors(IPluginUiModule? uiModule, IPlugin? plugin)
    {
        try
        {
            (uiModule as IDisposable)?.Dispose();
        }
        catch
        {
        }

        if (ReferenceEquals(plugin, uiModule))
        {
            return;
        }

        try
        {
            plugin?.Dispose();
        }
        catch
        {
        }
    }

    private static IReadOnlyList<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            var types = exception.Types
                .Where(type => type is not null)
                .Cast<Type>()
                .ToArray();

            if (types.Length > 0)
            {
                return types;
            }

            var loaderMessages = exception.LoaderExceptions
                .Where(loaderException => loaderException is not null)
                .Select(loaderException => loaderException!.Message);
            throw new InvalidOperationException(
                $"Не удалось прочитать типы из `{assembly.FullName}`: {string.Join("; ", loaderMessages)}",
                exception);
        }
    }
}
