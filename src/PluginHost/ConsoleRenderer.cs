namespace TestNetAssemblyLink.PluginHost;

public static class ConsoleRenderer
{
    public static void RenderHelp(string defaultFeedDirectory)
    {
        Console.WriteLine("Динамический хост .NET 10");
        Console.WriteLine();
        Console.WriteLine("Команды запуска:");
        Console.WriteLine("  dotnet run --project src/PluginHost -- --auto");
        Console.WriteLine("  dotnet run --project src/PluginHost -- --feed <путь> --auto");
        Console.WriteLine();
        Console.WriteLine($"Feed по умолчанию: {defaultFeedDirectory}");
        Console.WriteLine("Плагины загружаются только из feed-каталога и читаются в память как байты.");
        Console.WriteLine();
        Console.WriteLine("Интерактивные команды:");
        Console.WriteLine("  load                 - атомарно обновить плагины из feed");
        Console.WriteLine("  load <package-id>    - загрузить или заменить один пакет");
        Console.WriteLine("  unload <plugin-id>   - выгрузить один плагин");
        Console.WriteLine("  unload-all           - выгрузить все плагины");
        Console.WriteLine("  exit                 - завершить процесс");
    }

    public static void RenderStart(string feedDirectory)
    {
        Console.WriteLine("Динамический хост .NET 10");
        Console.WriteLine($"Feed: {feedDirectory}");
        Console.WriteLine("На старте хост не подключает ни один UI модуль.");
        Console.WriteLine();
        Console.WriteLine("Команды: load, unload <plugin-id>, unload-all, help, exit");
    }

    public static void RenderLoadedPlugins(IReadOnlyList<LoadedPlugin> loadedPlugins)
    {
        Console.WriteLine($"Загружено модулей: {loadedPlugins.Count}");

        if (loadedPlugins.Count == 0)
        {
            Console.WriteLine("Пакеты плагинов не найдены.");
            return;
        }

        foreach (var loadedPlugin in loadedPlugins)
        {
            if (!loadedPlugin.HasUi)
            {
                Console.WriteLine();
                Console.WriteLine($"[{loadedPlugin.DisplayName}] lifecycle-модуль `{loadedPlugin.PluginId}` готов (без UI).");
                continue;
            }

            var surface = loadedPlugin.Render();

            Console.WriteLine();
            Console.WriteLine($"[{loadedPlugin.DisplayName}] {surface.Title}");
            Console.WriteLine(surface.Summary);

            foreach (var row in surface.Rows)
            {
                Console.WriteLine($"  {row.Label}: {row.Value}");
            }

            Console.WriteLine("  Команды:");
            foreach (var command in surface.Commands)
            {
                Console.WriteLine($"    {command.Name} - {command.Caption}");
            }
        }
    }

    public static void RenderError(string message)
    {
        Console.WriteLine($"Ошибка: {message}");
    }
}
