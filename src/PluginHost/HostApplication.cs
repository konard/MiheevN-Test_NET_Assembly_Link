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
            ConsoleRenderer.RenderHelp(options.PluginFeedLocation);
            return 0;
        }

        using var httpClient = options.PluginFeedUrl is null ? null : new HttpClient();
        IPluginPackageSource packageSource = options.PluginFeedUrl is null
            ? new FilePluginPackageSource(options.PluginFeedDirectory)
            : new HttpPluginPackageSource(httpClient!, options.PluginFeedUrl);
        using var catalog = new PluginCatalog(packageSource, new InMemoryPluginLoader());

        if (options.AutoLoad)
        {
            try
            {
                var loadedPlugins = await catalog.RefreshAsync(cancellationToken);
                ConsoleRenderer.RenderLoadedPlugins(loadedPlugins);
                return loadedPlugins.Count > 0 ? 0 : 2;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ConsoleRenderer.RenderError($"Не удалось загрузить плагины: {exception.Message}");
                return 3;
            }
        }

        return await RunInteractiveAsync(catalog, options, cancellationToken);
    }

    private static async Task<int> RunInteractiveAsync(
        PluginCatalog catalog,
        HostOptions options,
        CancellationToken cancellationToken)
    {
        ConsoleRenderer.RenderStart(options.PluginFeedLocation);

        while (!cancellationToken.IsCancellationRequested)
        {
            Console.Write("> ");
            var command = Console.ReadLine();
            if (command is null)
            {
                return 0;
            }

            var commandParts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var commandName = commandParts.FirstOrDefault()?.ToLowerInvariant() ?? string.Empty;

            try
            {
                switch (commandName)
                {
                    case "":
                    case "load":
                    case "reload":
                        Console.WriteLine("Скачивание пакетов в память и подключение UI модулей...");
                        var loadedPlugins = await catalog.RefreshAsync(cancellationToken);
                        ConsoleRenderer.RenderLoadedPlugins(loadedPlugins);
                        break;

                    case "unload" when commandParts.Length == 2:
                        if (catalog.Unload(commandParts[1]))
                        {
                            Console.WriteLine($"Плагин `{commandParts[1]}` выгружен.");
                        }
                        else
                        {
                            ConsoleRenderer.RenderError($"Плагин `{commandParts[1]}` не найден.");
                        }
                        break;

                    case "unload":
                        ConsoleRenderer.RenderError("Укажите идентификатор: unload <plugin-id>.");
                        break;

                    case "unload-all":
                        catalog.UnloadAll();
                        Console.WriteLine("Все плагины выгружены.");
                        break;

                    case "help":
                        ConsoleRenderer.RenderHelp(options.PluginFeedLocation);
                        break;

                    case "exit":
                    case "quit":
                        return 0;

                    default:
                        Console.WriteLine("Неизвестная команда. Доступны: load, unload <plugin-id>, unload-all, help, exit.");
                        break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                ConsoleRenderer.RenderError(exception.Message);
            }
        }

        return 0;
    }
}
