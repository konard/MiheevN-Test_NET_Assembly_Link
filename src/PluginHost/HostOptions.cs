namespace TestNetAssemblyLink.PluginHost;

public sealed record HostOptions(
    string PluginFeedDirectory,
    bool AutoLoad,
    bool ShowHelp,
    string ErrorMessage)
{
    public bool IsValid => string.IsNullOrEmpty(ErrorMessage);

    public static HostOptions Parse(IReadOnlyList<string> args)
    {
        var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
        var autoLoad = false;
        var showHelp = false;

        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            switch (arg)
            {
                case "--auto":
                    autoLoad = true;
                    break;

                case "--help":
                case "-h":
                    showHelp = true;
                    break;

                case "--feed":
                case "--plugin-feed":
                    if (index + 1 >= args.Count)
                    {
                        return Invalid("После --feed нужно указать путь к каталогу пакетов.");
                    }

                    feedDirectory = Path.GetFullPath(args[++index]);
                    break;

                default:
                    return Invalid($"Неизвестный аргумент `{arg}`.");
            }
        }

        return new HostOptions(feedDirectory, autoLoad, showHelp, string.Empty);
    }

    private static HostOptions Invalid(string message) =>
        new(RepositoryPaths.DefaultPluginFeedDirectory(), false, false, message);
}
