namespace TestNetAssemblyLink.PluginHost;

public static class HostApplication
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var options = HostOptions.Parse(args);
        if (!options.IsValid)
        {
            ConsoleRenderer.RenderError(options.ErrorMessage);
            Console.WriteLine();
            ConsoleRenderer.RenderHelp(RepositoryPaths.DefaultPluginFeedDirectory());
            return 1;
        }

        if (options.ShowHelp)
        {
            ConsoleRenderer.RenderHelp(options.PluginFeedDirectory);
            return 0;
        }

        using var catalog = new PluginCatalog(
            new FilePluginPackageSource(options.PluginFeedDirectory),
            new InMemoryPluginLoader());

        if (options.AutoLoad)
        {
            var loadedPlugins = await catalog.RefreshAsync(cancellationToken);
            ConsoleRenderer.RenderLoadedPlugins(loadedPlugins);
            return loadedPlugins.Count > 0 ? 0 : 2;
        }

        return await RunInteractiveAsync(catalog, options, cancellationToken);
    }

    private static async Task<int> RunInteractiveAsync(
        PluginCatalog catalog,
        HostOptions options,
        CancellationToken cancellationToken)
    {
        ConsoleRenderer.RenderStart(options.PluginFeedDirectory);

        while (!cancellationToken.IsCancellationRequested)
        {
            Console.Write("> ");
            var command = Console.ReadLine();
            if (command is null)
            {
                return 0;
            }

            switch (command.Trim().ToLowerInvariant())
            {
                case "":
                case "load":
                case "reload":
                    Console.WriteLine("Скачивание пакетов в память и подключение UI модулей...");
                    var loadedPlugins = await catalog.RefreshAsync(cancellationToken);
                    ConsoleRenderer.RenderLoadedPlugins(loadedPlugins);
                    break;

                case "help":
                    ConsoleRenderer.RenderHelp(options.PluginFeedDirectory);
                    break;

                case "exit":
                case "quit":
                    return 0;

                default:
                    Console.WriteLine("Неизвестная команда. Доступны: load, help, exit.");
                    break;
            }
        }

        return 0;
    }
}
