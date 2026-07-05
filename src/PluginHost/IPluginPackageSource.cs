namespace TestNetAssemblyLink.PluginHost;

public interface IPluginPackageSource
{
    Task<IReadOnlyList<PluginPackage>> DownloadPackagesAsync(CancellationToken cancellationToken = default);
}

public sealed record PluginPackage(
    string Id,
    string SourcePath,
    byte[] AssemblyBytes);
