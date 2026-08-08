namespace TestNetAssemblyLink.PluginHost;

public sealed class FilePluginPackageSource : IPluginPackageSource
{
    private readonly string _feedDirectory;

    public FilePluginPackageSource(string feedDirectory)
    {
        _feedDirectory = Path.GetFullPath(feedDirectory);
    }

    public async Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_feedDirectory))
        {
            return Array.Empty<PluginPackage>();
        }

        var files = Directory
            .EnumerateFiles(_feedDirectory, "*.plugin.dll", SearchOption.TopDirectoryOnly)
            .Order(StringComparer.OrdinalIgnoreCase);

        var packages = new List<PluginPackage>();
        foreach (var file in files)
        {
            packages.Add(await ReadPackageAsync(file, cancellationToken).ConfigureAwait(false));
        }

        return packages;
    }

    public async Task<PluginPackage?> DownloadPackageAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);

        if (!Directory.Exists(_feedDirectory))
        {
            return null;
        }

        var file = Directory
            .EnumerateFiles(_feedDirectory, "*.plugin.dll", SearchOption.TopDirectoryOnly)
            .SingleOrDefault(candidate =>
                string.Equals(GetPackageId(candidate), packageId, StringComparison.OrdinalIgnoreCase));

        return file is null
            ? null
            : await ReadPackageAsync(file, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<PluginPackage> ReadPackageAsync(
        string file,
        CancellationToken cancellationToken)
    {
        var packageId = GetPackageId(file);
        var assemblyBytes = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
        var dependencyDirectory = Path.Combine(
            Path.GetDirectoryName(file) ?? string.Empty,
            $"{packageId}.dependencies");
        var privateAssemblies = new List<PluginPrivateAssembly>();

        if (Directory.Exists(dependencyDirectory))
        {
            foreach (var dependencyFile in Directory
                         .EnumerateFiles(dependencyDirectory, "*.dll", SearchOption.TopDirectoryOnly)
                         .Order(StringComparer.OrdinalIgnoreCase))
            {
                privateAssemblies.Add(new PluginPrivateAssembly(
                    Path.GetFileNameWithoutExtension(dependencyFile),
                    Path.GetFullPath(dependencyFile),
                    await File.ReadAllBytesAsync(dependencyFile, cancellationToken).ConfigureAwait(false)));
            }
        }

        return new PluginPackage(packageId, Path.GetFullPath(file), assemblyBytes, privateAssemblies);
    }

    private static string GetPackageId(string file)
    {
        var withoutDll = Path.GetFileNameWithoutExtension(file);
        return Path.GetFileNameWithoutExtension(withoutDll);
    }
}
