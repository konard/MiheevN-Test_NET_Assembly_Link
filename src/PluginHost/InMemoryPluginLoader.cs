using System.Reflection;
using DynamicPlugin.Contracts;

namespace TestNetAssemblyLink.PluginHost;

public sealed class InMemoryPluginLoader
{
    public LoadedPlugin Load(PluginPackage package)
    {
        var loadContext = new InMemoryPluginLoadContext(package.Id);

        try
        {
            using var assemblyStream = new MemoryStream(package.AssemblyBytes, writable: false);
            var assembly = loadContext.LoadFromStream(assemblyStream);
            var pluginType = FindPluginType(assembly);
            var plugin = (IRealtimePlugin)Activator.CreateInstance(pluginType)!;

            return new LoadedPlugin(
                package,
                plugin,
                plugin.CreateUiModule(),
                assembly.FullName ?? assembly.GetName().Name ?? package.Id,
                loadContext);
        }
        catch
        {
            loadContext.Unload();
            throw;
        }
    }

    private static Type FindPluginType(Assembly assembly)
    {
        var candidates = GetLoadableTypes(assembly)
            .Where(type =>
                typeof(IRealtimePlugin).IsAssignableFrom(type) &&
                type is { IsAbstract: false, IsInterface: false } &&
                type.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .ToArray();

        return candidates.Length switch
        {
            1 => candidates[0],
            0 => throw new InvalidOperationException($"В сборке `{assembly.FullName}` не найден публичный плагин IRealtimePlugin."),
            _ => throw new InvalidOperationException($"В сборке `{assembly.FullName}` найдено несколько плагинов IRealtimePlugin.")
        };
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
