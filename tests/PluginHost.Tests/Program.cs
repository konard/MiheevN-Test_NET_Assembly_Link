using TestNetAssemblyLink.PluginHost;

var tests = new (string Name, Func<Task> Run)[]
{
    ("хост не ссылается на конкретные плагины", HostProjectDoesNotReferenceConcretePlugins),
    ("сборка создает внешний каталог пакетов плагинов", PluginFeedContainsBuiltPackages),
    ("плагины загружаются из байтов в памяти", PluginsLoadFromMemoryAndExposeUi),
    ("автоматический режим хоста показывает UI модулей", HostAutoModeRendersLoadedModules)
};

var failures = new List<string>();

foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS: {test.Name}");
    }
    catch (Exception exception)
    {
        failures.Add($"{test.Name}: {exception.Message}");
        Console.WriteLine($"FAIL: {test.Name}");
        Console.WriteLine(exception);
    }
}

if (failures.Count > 0)
{
    Console.WriteLine();
    Console.WriteLine("Проваленные проверки:");
    foreach (var failure in failures)
    {
        Console.WriteLine($"- {failure}");
    }

    return 1;
}

Console.WriteLine();
Console.WriteLine("Все проверки прошли.");
return 0;

static Task HostProjectDoesNotReferenceConcretePlugins()
{
    var root = RepositoryPaths.FindRepositoryRoot();
    var hostProjectPath = Path.Combine(root, "src", "PluginHost", "PluginHost.csproj");
    var hostProject = File.ReadAllText(hostProjectPath);

    Assert.DoesNotContain("GreetingPlugin", hostProject);
    Assert.DoesNotContain("TimePlugin", hostProject);
    Assert.DoesNotContain("src\\Plugins", hostProject);
    Assert.DoesNotContain("src/Plugins", hostProject);

    return Task.CompletedTask;
}

static Task PluginFeedContainsBuiltPackages()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    Assert.True(Directory.Exists(feedDirectory), $"Каталог пакетов не найден: {feedDirectory}");

    var packages = Directory.GetFiles(feedDirectory, "*.plugin.dll")
        .Select(Path.GetFileName)
        .Order(StringComparer.Ordinal)
        .ToArray();

    Assert.SequenceEqual(
        new[] { "GreetingPlugin.plugin.dll", "TimePlugin.plugin.dll" },
        packages);

    var testOutputDirectory = AppContext.BaseDirectory;
    Assert.False(File.Exists(Path.Combine(testOutputDirectory, "GreetingPlugin.dll")), "GreetingPlugin.dll не должен лежать рядом с хостом/тестовым процессом.");
    Assert.False(File.Exists(Path.Combine(testOutputDirectory, "TimePlugin.dll")), "TimePlugin.dll не должен лежать рядом с хостом/тестовым процессом.");

    return Task.CompletedTask;
}

static async Task PluginsLoadFromMemoryAndExposeUi()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    var source = new FilePluginPackageSource(feedDirectory);
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var loadedPlugins = await catalog.RefreshAsync();
    Assert.Equal(2, loadedPlugins.Count);

    var pluginNames = loadedPlugins
        .Select(plugin => plugin.Instance.DisplayName)
        .Order(StringComparer.Ordinal)
        .ToArray();

    Assert.SequenceEqual(new[] { "Время", "Приветствие" }, pluginNames);

    foreach (var loadedPlugin in loadedPlugins)
    {
        Assert.True(loadedPlugin.Package.AssemblyBytes.Length > 0, "Пакет должен быть прочитан в память.");
        Assert.True(loadedPlugin.Package.SourcePath.EndsWith(".plugin.dll", StringComparison.Ordinal), "Пакет должен прийти из внешнего feed-каталога.");

        var surface = loadedPlugin.Render();
        Assert.False(string.IsNullOrWhiteSpace(surface.Title), "UI модуль должен возвращать заголовок.");
        Assert.True(surface.Rows.Count > 0, "UI модуль должен возвращать строки для отображения.");
        Assert.True(surface.Commands.Count > 0, "UI модуль должен возвращать команды.");
    }
}

static async Task HostAutoModeRendersLoadedModules()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    var originalOut = Console.Out;
    using var writer = new StringWriter();

    try
    {
        Console.SetOut(writer);
        var exitCode = await HostApplication.RunAsync(new[] { "--feed", feedDirectory, "--auto" });

        Assert.Equal(0, exitCode);
        var output = writer.ToString();
        Assert.Contains("Приветствие", output);
        Assert.Contains("Время", output);
        Assert.Contains("Загружено модулей: 2", output);
    }
    finally
    {
        Console.SetOut(originalOut);
    }
}

static class Assert
{
    public static void True(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void False(bool value, string message)
    {
        if (value)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Ожидалось `{expected}`, получено `{actual}`.");
        }
    }

    public static void SequenceEqual<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual)
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException($"Ожидалась последовательность `{string.Join(", ", expected)}`, получена `{string.Join(", ", actual)}`.");
        }
    }

    public static void Contains(string expectedPart, string actual)
    {
        if (!actual.Contains(expectedPart, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Текст не содержит `{expectedPart}`.");
        }
    }

    public static void DoesNotContain(string forbiddenPart, string actual)
    {
        if (actual.Contains(forbiddenPart, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Текст не должен содержать `{forbiddenPart}`.");
        }
    }
}
