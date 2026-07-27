using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using TestNetAssemblyLink.PluginHost;

var tests = new (string Name, Func<Task> Run)[]
{
    ("хост не ссылается на конкретные плагины", HostProjectDoesNotReferenceConcretePlugins),
    ("сборка создает внешний каталог пакетов плагинов", PluginFeedContainsBuiltPackages),
    ("хост поддерживает только локальный feed", HostSupportsOnlyLocalFeed),
    ("HTTP feed скачивает индекс и пакеты в память", HttpFeedDownloadsPackagesIntoMemory),
    ("параметры удаленного feed проверяются однозначно", RemoteFeedOptionsAreValidated),
    ("плагины загружаются из байтов в памяти", PluginsLoadFromMemoryAndExposeUi),
    ("выгруженный контекст освобождается при сохраненном дескрипторе", DisposedPluginReleasesLoadContext),
    ("каталог выгружает выбранный плагин по идентификатору", CatalogUnloadsSelectedPlugin),
    ("ошибка обновления сохраняет работающие плагины", FailedRefreshKeepsWorkingPlugins),
    ("автоматический режим хоста показывает UI модулей", HostAutoModeRendersLoadedModules),
    ("режимы хоста безопасно сообщают о поврежденном пакете", HostModesReportBrokenPackage),
    ("интерактивный режим загружает и выгружает плагины", HostInteractiveModeLoadsAndUnloadsModules)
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

static Task HostSupportsOnlyLocalFeed()
{
    var feedDirectory = Path.Combine(Path.GetTempPath(), "plugin-feed");
    var localFeed = HostOptions.Parse(new[] { "--feed", feedDirectory, "--auto" });

    Assert.True(localFeed.IsValid, localFeed.ErrorMessage);
    Assert.Equal(Path.GetFullPath(feedDirectory), localFeed.PluginFeedDirectory);
    Assert.True(localFeed.AutoLoad, "Параметр --auto должен сочетаться с локальным feed.");

    var remoteFeed = HostOptions.Parse(
        new[] { "--feed-url", "https://plugins.example.test/index.json" });

    Assert.False(remoteFeed.IsValid, "Удаленный feed не должен входить в локальный пример.");
    Assert.Contains("Неизвестный аргумент", remoteFeed.ErrorMessage);

    return Task.CompletedTask;
}

static async Task HttpFeedDownloadsPackagesIntoMemory()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    var greetingBytes = await File.ReadAllBytesAsync(Path.Combine(feedDirectory, "GreetingPlugin.plugin.dll"));
    var timeBytes = await File.ReadAllBytesAsync(Path.Combine(feedDirectory, "TimePlugin.plugin.dll"));
    var indexUri = new Uri("https://plugins.example.test/v1/index.json");
    var handler = new StubHttpMessageHandler(new Dictionary<string, byte[]>
    {
        [indexUri.AbsoluteUri] =
            """{"packages":["GreetingPlugin.plugin.dll","nested/TimePlugin.plugin.dll"]}"""u8.ToArray(),
        ["https://plugins.example.test/v1/GreetingPlugin.plugin.dll"] = greetingBytes,
        ["https://plugins.example.test/v1/nested/TimePlugin.plugin.dll"] = timeBytes
    });
    using var httpClient = new HttpClient(handler);
    var source = new HttpPluginPackageSource(httpClient, indexUri);

    var packages = await source.DownloadPackagesAsync();

    Assert.SequenceEqual(
        new[] { "GreetingPlugin", "TimePlugin" },
        packages.Select(package => package.Id).ToArray());
    Assert.SequenceEqual(greetingBytes, packages[0].AssemblyBytes);
    Assert.SequenceEqual(timeBytes, packages[1].AssemblyBytes);
    Assert.Equal(
        "https://plugins.example.test/v1/nested/TimePlugin.plugin.dll",
        packages[1].SourcePath);
    Assert.SequenceEqual(
        new[]
        {
            indexUri.AbsoluteUri,
            "https://plugins.example.test/v1/GreetingPlugin.plugin.dll",
            "https://plugins.example.test/v1/nested/TimePlugin.plugin.dll"
        },
        handler.RequestUris);
}

static Task RemoteFeedOptionsAreValidated()
{
    var options = HostOptions.Parse(
        new[] { "--feed-url", "https://plugins.example.test/v1/index.json", "--auto" });

    Assert.True(options.IsValid, options.ErrorMessage);
    Assert.Equal(new Uri("https://plugins.example.test/v1/index.json"), options.PluginFeedUrl);
    Assert.True(options.AutoLoad, "Параметр --auto должен сочетаться с удаленным feed.");

    var unsupportedScheme = HostOptions.Parse(new[] { "--feed-url", "file:///tmp/index.json" });
    Assert.False(unsupportedScheme.IsValid, "Для удаленного feed разрешены только HTTP(S) URL.");
    Assert.Contains("HTTP", unsupportedScheme.ErrorMessage);

    var conflictingSources = HostOptions.Parse(
        new[] { "--feed", "/tmp/plugins", "--feed-url", "https://plugins.example.test/index.json" });
    Assert.False(conflictingSources.IsValid, "Нельзя одновременно задавать локальный и удаленный feed.");
    Assert.Contains("одновременно", conflictingSources.ErrorMessage);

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

static async Task DisposedPluginReleasesLoadContext()
{
    var source = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var packages = await source.DownloadPackagesAsync();
    var unloadedPlugin = LoadDisposeAndReleaseContext(packages[0]);

    for (var attempt = 0; attempt < 10 && unloadedPlugin.LoadContextReference.IsAlive; attempt++)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    Assert.False(unloadedPlugin.LoadContextReference.IsAlive, "Collectible AssemblyLoadContext должен освобождаться после Dispose, даже если дескриптор LoadedPlugin остается достижимым.");
    GC.KeepAlive(unloadedPlugin.Plugin);
}

[MethodImpl(MethodImplOptions.NoInlining)]
static (LoadedPlugin Plugin, WeakReference LoadContextReference) LoadDisposeAndReleaseContext(PluginPackage package)
{
    var loadedPlugin = new InMemoryPluginLoader().Load(package);
    var loadContext = AssemblyLoadContext.GetLoadContext(loadedPlugin.Instance.GetType().Assembly)
        ?? throw new InvalidOperationException("Контекст загрузки плагина не найден.");
    var loadContextReference = new WeakReference(loadContext);

    loadedPlugin.Dispose();

    return (loadedPlugin, loadContextReference);
}

static async Task FailedRefreshKeepsWorkingPlugins()
{
    var fileSource = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var validPackages = await fileSource.DownloadPackagesAsync();
    var source = new MutablePluginPackageSource(validPackages.Take(1).ToArray());
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var originalPlugin = (await catalog.RefreshAsync()).Single();
    source.Packages = new[]
    {
        validPackages[1],
        new PluginPackage("broken", "broken.plugin.dll", [0x00, 0x01, 0x02])
    };

    await Assert.ThrowsAsync<BadImageFormatException>(() => catalog.RefreshAsync());

    Assert.Same(originalPlugin, catalog.LoadedPlugins.Single());
    Assert.False(string.IsNullOrWhiteSpace(originalPlugin.Render().Title), "Исходный плагин должен продолжать работать после неудачного обновления.");

    source.Packages = new[] { validPackages[1], validPackages[1] };
    await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.RefreshAsync());

    Assert.Same(originalPlugin, catalog.LoadedPlugins.Single());
    Assert.False(string.IsNullOrWhiteSpace(originalPlugin.Render().Title), "Исходный плагин должен продолжать работать после получения повторяющегося идентификатора.");
}

static async Task CatalogUnloadsSelectedPlugin()
{
    var source = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());
    var loadedPlugins = await catalog.RefreshAsync();
    var greetingPlugin = loadedPlugins.Single(plugin => plugin.PluginId == "greeting");

    Assert.True(catalog.Unload("GREETING"), "Каталог должен находить идентификатор без учета регистра.");
    Assert.Equal(1, catalog.LoadedPlugins.Count);
    Assert.True(greetingPlugin.IsDisposed, "Дескриптор выгруженного плагина должен быть закрыт.");
    Assert.Throws<ObjectDisposedException>(() => greetingPlugin.Render());
    Assert.False(catalog.Unload("greeting"), "Повторная выгрузка отсутствующего плагина должна вернуть false.");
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

static async Task HostInteractiveModeLoadsAndUnloadsModules()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    var originalIn = Console.In;
    var originalOut = Console.Out;
    using var reader = new StringReader("load\nunload greeting\nunload-all\nexit\n");
    using var writer = new StringWriter();

    try
    {
        Console.SetIn(reader);
        Console.SetOut(writer);
        var exitCode = await HostApplication.RunAsync(new[] { "--feed", feedDirectory });

        Assert.Equal(0, exitCode);
        var output = writer.ToString();
        Assert.Contains("Загружено модулей: 2", output);
        Assert.Contains("Плагин `greeting` выгружен.", output);
        Assert.Contains("Все плагины выгружены.", output);
    }
    finally
    {
        Console.SetIn(originalIn);
        Console.SetOut(originalOut);
    }
}

static async Task HostModesReportBrokenPackage()
{
    var feedDirectory = Path.Combine(Path.GetTempPath(), $"plugin-host-broken-feed-{Guid.NewGuid():N}");
    Directory.CreateDirectory(feedDirectory);
    await File.WriteAllBytesAsync(Path.Combine(feedDirectory, "broken.plugin.dll"), [0x00, 0x01, 0x02]);

    var originalIn = Console.In;
    var originalOut = Console.Out;
    using var reader = new StringReader("load\nexit\n");
    using var writer = new StringWriter();

    try
    {
        Console.SetOut(writer);
        var exitCode = await HostApplication.RunAsync(new[] { "--feed", feedDirectory, "--auto" });

        Assert.Equal(3, exitCode);
        Assert.Contains("Ошибка:", writer.ToString());

        writer.GetStringBuilder().Clear();
        Console.SetIn(reader);
        var interactiveExitCode = await HostApplication.RunAsync(new[] { "--feed", feedDirectory });

        Assert.Equal(0, interactiveExitCode);
        Assert.Contains("Ошибка:", writer.ToString());
    }
    finally
    {
        Console.SetIn(originalIn);
        Console.SetOut(originalOut);
        Directory.Delete(feedDirectory, recursive: true);
    }
}

sealed class MutablePluginPackageSource(IReadOnlyList<PluginPackage> packages) : IPluginPackageSource
{
    public IReadOnlyList<PluginPackage> Packages { get; set; } = packages;

    public Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Packages);
}

sealed class StubHttpMessageHandler(IReadOnlyDictionary<string, byte[]> responses) : HttpMessageHandler
{
    public List<string> RequestUris { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var requestUri = request.RequestUri?.AbsoluteUri
            ?? throw new InvalidOperationException("Тестовый HTTP запрос должен содержать абсолютный URL.");
        RequestUris.Add(requestUri);

        var response = responses.TryGetValue(requestUri, out var content)
            ? new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(content)
            }
            : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        response.RequestMessage = request;

        return Task.FromResult(response);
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

    public static void Same(object expected, object actual)
    {
        if (!ReferenceEquals(expected, actual))
        {
            throw new InvalidOperationException("Ожидалась та же ссылка на объект.");
        }
    }

    public static async Task ThrowsAsync<TException>(Func<Task> action)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"Ожидалось исключение {typeof(TException).Name}.");
    }

    public static void Throws<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException($"Ожидалось исключение {typeof(TException).Name}.");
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
