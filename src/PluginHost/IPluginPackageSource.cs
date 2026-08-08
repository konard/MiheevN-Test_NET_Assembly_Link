namespace TestNetAssemblyLink.PluginHost;

public interface IPluginPackageSource
{
    Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(CancellationToken cancellationToken = default);

    Task<PluginPackage?> DownloadPackageAsync(
        string packageId,
        CancellationToken cancellationToken = default);
}

public sealed record PluginPackage
{
    public PluginPackage(
        string id,
        string sourcePath,
        byte[] assemblyBytes,
        IReadOnlyList<PluginPrivateAssembly>? privateAssemblies = null)
    {
        Id = id;
        SourcePath = sourcePath;
        AssemblyBytes = assemblyBytes;
        PrivateAssemblies = privateAssemblies ?? Array.Empty<PluginPrivateAssembly>();
    }

    public string Id { get; }

    public string SourcePath { get; }

    public byte[] AssemblyBytes { get; }

    public IReadOnlyList<PluginPrivateAssembly> PrivateAssemblies { get; }
}

public sealed record PluginPrivateAssembly(
    string AssemblyName,
    string SourcePath,
    byte[] AssemblyBytes);
