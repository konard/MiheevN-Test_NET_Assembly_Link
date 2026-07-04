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
            var bytes = await File.ReadAllBytesAsync(file, cancellationToken);
            packages.Add(new PluginPackage(GetPackageId(file), Path.GetFullPath(file), bytes));
        }

        return packages;
    }

    private static string GetPackageId(string file)
    {
        var withoutDll = Path.GetFileNameWithoutExtension(file);
        return Path.GetFileNameWithoutExtension(withoutDll);
    }
}
