using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using DynamicPlugin.Contracts;
using TestNetAssemblyLink.PluginHost;

var tests = new (string Name, Func<Task> Run)[]
{
    ("хост не ссылается на конкретные плагины", HostProjectDoesNotReferenceConcretePlugins),
    ("сборка создает внешний каталог пакетов плагинов", PluginFeedContainsBuiltPackages),
    ("хост поддерживает только локальный feed", HostSupportsOnlyLocalFeed),
    ("плагины загружаются из байтов в памяти", PluginsLoadFromMemoryAndExposeUi),
    ("контракт жизненного цикла не зависит от UI", PluginLifecycleDoesNotRequireUi),
    ("private-зависимость загружается из памяти и выгружается вместе с плагином", PrivateDependencyLoadsAndUnloadsWithPlugin),
    ("асинхронная подготовка сохраняет старый атомарный snapshot", AsyncPreparationKeepsPublishedSnapshot),
    ("выгруженный контекст освобождается при сохраненном дескрипторе", DisposedPluginReleasesLoadContext),
    ("каталог выгружает выбранный плагин по идентификатору", CatalogUnloadsSelectedPlugin),
    ("точечная замена сохраняет остальные плагины", TargetedReplacementKeepsOtherPlugins),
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
        new[] { "DependencyPlugin.plugin.dll", "GreetingPlugin.plugin.dll", "TimePlugin.plugin.dll" },
        packages);

    Assert.True(
        File.Exists(Path.Combine(feedDirectory, "DependencyPlugin.dependencies", "PrivatePluginDependency.dll")),
        "Private-зависимость должна публиковаться рядом с пакетом, но не как самостоятельный плагин.");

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
    Assert.False(
        typeof(HostOptions).GetProperties().Any(property => property.PropertyType == typeof(Uri)),
        "Настройки локального примера не должны содержать удаленный источник.");

    return Task.CompletedTask;
}

static async Task PluginsLoadFromMemoryAndExposeUi()
{
    var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
    var source = new FilePluginPackageSource(feedDirectory);
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var loadedPlugins = await catalog.RefreshAsync();
    Assert.Equal(3, loadedPlugins.Count);

    var pluginNames = loadedPlugins
        .Select(plugin => plugin.Instance.DisplayName)
        .Order(StringComparer.Ordinal)
        .ToArray();

    Assert.SequenceEqual(
        new[] { "Время", "Приватная зависимость загружена из памяти", "Приветствие" },
        pluginNames);

    foreach (var loadedPlugin in loadedPlugins)
    {
        Assert.True(loadedPlugin.Package.AssemblyBytes.Length > 0, "Пакет должен быть прочитан в память.");
        Assert.True(loadedPlugin.Package.SourcePath.EndsWith(".plugin.dll", StringComparison.Ordinal), "Пакет должен прийти из внешнего feed-каталога.");

        if (!loadedPlugin.HasUi)
        {
            continue;
        }

        var surface = loadedPlugin.Render();
        Assert.False(string.IsNullOrWhiteSpace(surface.Title), "UI модуль должен возвращать заголовок.");
        Assert.True(surface.Rows.Count > 0, "UI модуль должен возвращать строки для отображения.");
        Assert.True(surface.Commands.Count > 0, "UI модуль должен возвращать команды.");
    }
}

static Task PluginLifecycleDoesNotRequireUi()
{
    Assert.False(
        typeof(IPlugin).GetMembers().Any(member => member.Name.Contains("Ui", StringComparison.Ordinal)),
        "Базовый lifecycle-контракт не должен содержать UI-типы.");
    Assert.True(typeof(IPlugin).IsAssignableFrom(typeof(IRealtimePlugin)), "UI-плагин должен расширять базовый lifecycle-контракт.");

    return Task.CompletedTask;
}

static async Task PrivateDependencyLoadsAndUnloadsWithPlugin()
{
    var source = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var package = await source.DownloadPackageAsync("DependencyPlugin")
        ?? throw new InvalidOperationException("Пакет DependencyPlugin не найден.");

    Assert.True(
        package.PrivateAssemblies.Any(dependency => dependency.AssemblyName == "PrivatePluginDependency"),
        "Пакет должен содержать private-зависимость в памяти.");

    var unloadedPlugin = LoadVerifyAndDisposePrivateDependency(package);
    ForceCollect(unloadedPlugin.LoadContextReference);
    Assert.False(unloadedPlugin.LoadContextReference.IsAlive, "Контекст с private-зависимостью должен освобождаться после выгрузки.");
    GC.KeepAlive(unloadedPlugin.Plugin);
}

[MethodImpl(MethodImplOptions.NoInlining)]
static (LoadedPlugin Plugin, WeakReference LoadContextReference) LoadVerifyAndDisposePrivateDependency(
    PluginPackage package)
{
    var loadedPlugin = new InMemoryPluginLoader().LoadAsync(package).GetAwaiter().GetResult();
    Assert.True(loadedPlugin.Instance.IsReady, "Плагин должен быть готов до публикации.");
    Assert.False(loadedPlugin.HasUi, "UI должен быть опциональным и отсутствовать у lifecycle-only плагина.");

    var loadContext = AssemblyLoadContext.GetLoadContext(loadedPlugin.Instance.GetType().Assembly)
        ?? throw new InvalidOperationException("Контекст загрузки плагина не найден.");
    var dependencyAssembly = loadContext.Assemblies.Single(assembly => assembly.GetName().Name == "PrivatePluginDependency");
    Assert.Same(loadContext, AssemblyLoadContext.GetLoadContext(dependencyAssembly)!);
    Assert.False(ReferenceEquals(AssemblyLoadContext.Default, loadContext), "Private-зависимость не должна загружаться в default context.");
    var contractType = loadedPlugin.Instance.GetType().GetInterfaces()
        .Single(type => type.FullName == typeof(IPlugin).FullName);
    Assert.Same(typeof(IPlugin), contractType);
    Assert.Same(AssemblyLoadContext.Default, AssemblyLoadContext.GetLoadContext(contractType.Assembly)!);
    _ = new InMemoryPluginLoader([typeof(PluginCatalog).Assembly]);
    Assert.Throws<ArgumentException>(() =>
        _ = new InMemoryPluginLoader([loadedPlugin.Instance.GetType().Assembly]));

    var loadContextReference = new WeakReference(loadContext);
    loadedPlugin.Dispose();
    return (loadedPlugin, loadContextReference);
}

static async Task AsyncPreparationKeepsPublishedSnapshot()
{
    var fileSource = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var packages = await fileSource.DownloadPackagesAsync();
    var greetingPackage = packages.Single(package => package.Id == "GreetingPlugin");
    var dependencyPackage = packages.Single(package => package.Id == "DependencyPlugin");
    var timePackage = packages.Single(package => package.Id == "TimePlugin");
    var source = new MutablePluginPackageSource([greetingPackage]);
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var originalSnapshot = await catalog.RefreshAsync();
    var originalPlugin = originalSnapshot.Single();
    source.Packages = [dependencyPackage, timePackage];

    var refreshTask = catalog.RefreshAsync();

    Assert.False(refreshTask.IsCompleted, "Подготовка пакетов должна выполняться асинхронно относительно вызывающего тика.");
    Assert.Same(originalSnapshot, catalog.LoadedPlugins);
    Assert.False(string.IsNullOrWhiteSpace(originalPlugin.Render().Title), "Опубликованный snapshot должен работать во время подготовки замены.");

    var refreshedSnapshot = await refreshTask;
    Assert.Equal(2, refreshedSnapshot.Count);
    Assert.True(originalPlugin.IsDisposed, "Старый snapshot должен выгружаться только после атомарной публикации нового.");
}

static async Task DisposedPluginReleasesLoadContext()
{
    var source = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var packages = await source.DownloadPackagesAsync();
    var unloadedPlugin = LoadDisposeAndReleaseContext(packages[0]);

    ForceCollect(unloadedPlugin.LoadContextReference);

    Assert.False(unloadedPlugin.LoadContextReference.IsAlive, "Collectible AssemblyLoadContext должен освобождаться после Dispose, даже если дескриптор LoadedPlugin остается достижимым.");
    GC.KeepAlive(unloadedPlugin.Plugin);
}

[MethodImpl(MethodImplOptions.NoInlining)]
static (LoadedPlugin Plugin, WeakReference LoadContextReference) LoadDisposeAndReleaseContext(PluginPackage package)
{
    var loadedPlugin = new InMemoryPluginLoader().LoadAsync(package).GetAwaiter().GetResult();
    var loadContext = AssemblyLoadContext.GetLoadContext(loadedPlugin.Instance.GetType().Assembly)
        ?? throw new InvalidOperationException("Контекст загрузки плагина не найден.");
    var loadContextReference = new WeakReference(loadContext);

    loadedPlugin.Dispose();

    return (loadedPlugin, loadContextReference);
}

[MethodImpl(MethodImplOptions.NoInlining)]
static WeakReference CaptureLoadContextReference(LoadedPlugin plugin)
{
    var loadContext = AssemblyLoadContext.GetLoadContext(plugin.Instance.GetType().Assembly)
        ?? throw new InvalidOperationException("Контекст загрузки плагина не найден.");
    return new WeakReference(loadContext);
}

static void ForceCollect(WeakReference reference)
{
    for (var attempt = 0; attempt < 10 && reference.IsAlive; attempt++)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}

static async Task FailedRefreshKeepsWorkingPlugins()
{
    var fileSource = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var validPackages = await fileSource.DownloadPackagesAsync();
    var greetingPackage = validPackages.Single(package => package.Id == "GreetingPlugin");
    var timePackage = validPackages.Single(package => package.Id == "TimePlugin");
    var source = new MutablePluginPackageSource([greetingPackage]);
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var originalPlugin = (await catalog.RefreshAsync()).Single();
    source.Packages = new[]
    {
        timePackage,
        new PluginPackage("broken", "broken.plugin.dll", [0x00, 0x01, 0x02])
    };

    await Assert.ThrowsAsync<BadImageFormatException>(() => catalog.RefreshAsync());

    Assert.Same(originalPlugin, catalog.LoadedPlugins.Single());
    Assert.False(string.IsNullOrWhiteSpace(originalPlugin.Render().Title), "Исходный плагин должен продолжать работать после неудачного обновления.");

    source.Packages = new[] { timePackage, timePackage };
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
    Assert.Equal(2, catalog.LoadedPlugins.Count);
    Assert.True(greetingPlugin.IsDisposed, "Дескриптор выгруженного плагина должен быть закрыт.");
    Assert.Throws<ObjectDisposedException>(() => greetingPlugin.Render());
    Assert.False(catalog.Unload("greeting"), "Повторная выгрузка отсутствующего плагина должна вернуть false.");
}

static async Task TargetedReplacementKeepsOtherPlugins()
{
    var fileSource = new FilePluginPackageSource(RepositoryPaths.DefaultPluginFeedDirectory());
    var packages = await fileSource.DownloadPackagesAsync();
    var source = new TrackingPluginPackageSource(packages);
    using var catalog = new PluginCatalog(source, new InMemoryPluginLoader());

    var initialPlugins = await catalog.RefreshAsync();
    var originalGreeting = initialPlugins.Single(plugin => plugin.PluginId == "greeting");
    var originalTime = initialPlugins.Single(plugin => plugin.PluginId == "time");
    var oldContextReference = CaptureLoadContextReference(originalGreeting);

    var replacement = await catalog.LoadOrReplaceAsync("GreetingPlugin");

    Assert.Equal(1, source.TargetedDownloads);
    Assert.Equal(1, source.FullDownloads);
    Assert.Equal("greeting", replacement.PluginId);
    Assert.True(originalGreeting.IsDisposed, "Замененный плагин должен быть выгружен после публикации нового.");
    Assert.Same(replacement, catalog.LoadedPlugins.Single(plugin => plugin.PluginId == "greeting"));
    Assert.Same(originalTime, catalog.LoadedPlugins.Single(plugin => plugin.PluginId == "time"));
    Assert.False(string.IsNullOrWhiteSpace(originalTime.Render().Title), "Незамененный плагин должен продолжать работать.");

    ForceCollect(oldContextReference);
    Assert.False(oldContextReference.IsAlive, "Контекст замененного плагина должен освобождаться.");

    source.TargetPackage = new PluginPackage("GreetingPlugin", "broken.plugin.dll", [0x00, 0x01, 0x02]);
    await Assert.ThrowsAsync<BadImageFormatException>(() => catalog.LoadOrReplaceAsync("GreetingPlugin"));

    Assert.Same(replacement, catalog.LoadedPlugins.Single(plugin => plugin.PluginId == "greeting"));
    Assert.Same(originalTime, catalog.LoadedPlugins.Single(plugin => plugin.PluginId == "time"));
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
        Assert.Contains("Загружено модулей: 3", output);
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
    using var reader = new StringReader("load\nload GreetingPlugin\nunload greeting\nunload-all\nexit\n");
    using var writer = new StringWriter();

    try
    {
        Console.SetIn(reader);
        Console.SetOut(writer);
        var exitCode = await HostApplication.RunAsync(new[] { "--feed", feedDirectory });

        Assert.Equal(0, exitCode);
        var output = writer.ToString();
        Assert.Contains("Загружено модулей: 3", output);
        Assert.Contains("Плагин `greeting` загружен или заменен.", output);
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

    public Task<PluginPackage?> DownloadPackageAsync(string packageId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Packages.SingleOrDefault(package =>
            string.Equals(package.Id, packageId, StringComparison.OrdinalIgnoreCase)));
}

sealed class TrackingPluginPackageSource(IReadOnlyList<PluginPackage> packages) : IPluginPackageSource
{
    public int FullDownloads { get; private set; }

    public int TargetedDownloads { get; private set; }

    public PluginPackage? TargetPackage { get; set; }

    public Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(CancellationToken cancellationToken = default)
    {
        FullDownloads++;
        return Task.FromResult(packages);
    }

    public Task<PluginPackage?> DownloadPackageAsync(string packageId, CancellationToken cancellationToken = default)
    {
        TargetedDownloads++;
        return Task.FromResult(
            TargetPackage ?? packages.SingleOrDefault(package =>
                string.Equals(package.Id, packageId, StringComparison.OrdinalIgnoreCase)));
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
