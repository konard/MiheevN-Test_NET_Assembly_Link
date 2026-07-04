namespace TestNetAssemblyLink.PluginHost;

public static class RepositoryPaths
{
    public static string FindRepositoryRoot(string? startDirectory = null)
    {
        var candidates = new[]
        {
            startDirectory,
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        };

        foreach (var candidate in candidates.Where(candidate => !string.IsNullOrWhiteSpace(candidate)))
        {
            var directory = GetDirectory(candidate!);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Test_NET_Assembly_Link.slnx")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    public static string DefaultPluginFeedDirectory(string? startDirectory = null) =>
        Path.Combine(FindRepositoryRoot(startDirectory), "artifacts", "plugin-feed");

    private static DirectoryInfo? GetDirectory(string path)
    {
        var fullPath = Path.GetFullPath(path);
        return Directory.Exists(fullPath)
            ? new DirectoryInfo(fullPath)
            : new FileInfo(fullPath).Directory;
    }
}
