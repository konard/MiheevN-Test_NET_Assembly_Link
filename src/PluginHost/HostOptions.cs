namespace TestNetAssemblyLink.PluginHost;

public sealed record HostOptions(
    string PluginFeedDirectory,
    Uri? PluginFeedUrl,
    bool AutoLoad,
    bool ShowHelp,
    string ErrorMessage)
{
    public bool IsValid => string.IsNullOrEmpty(ErrorMessage);

    public string PluginFeedLocation =>
        PluginFeedUrl?.AbsoluteUri ?? PluginFeedDirectory;

    public static HostOptions Parse(IReadOnlyList<string> args)
    {
        var feedDirectory = RepositoryPaths.DefaultPluginFeedDirectory();
        Uri? feedUrl = null;
        var hasExplicitFileFeed = false;
        var hasExplicitHttpFeed = false;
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

                    if (hasExplicitHttpFeed)
                    {
                        return Invalid("Нельзя одновременно указывать --feed и --feed-url.");
                    }

                    if (hasExplicitFileFeed)
                    {
                        return Invalid("Локальный feed можно указать только один раз.");
                    }

                    feedDirectory = Path.GetFullPath(args[++index]);
                    hasExplicitFileFeed = true;
                    break;

                case "--feed-url":
                    if (index + 1 >= args.Count)
                    {
                        return Invalid("После --feed-url нужно указать URL индекса пакетов.");
                    }

                    if (hasExplicitFileFeed)
                    {
                        return Invalid("Нельзя одновременно указывать --feed и --feed-url.");
                    }

                    if (hasExplicitHttpFeed)
                    {
                        return Invalid("Удаленный feed можно указать только один раз.");
                    }

                    var value = args[++index];
                    if (!Uri.TryCreate(value, UriKind.Absolute, out feedUrl) ||
                        (feedUrl.Scheme != Uri.UriSchemeHttp &&
                         feedUrl.Scheme != Uri.UriSchemeHttps))
                    {
                        return Invalid("После --feed-url нужен абсолютный HTTP(S) URL.");
                    }

                    hasExplicitHttpFeed = true;
                    break;

                default:
                    return Invalid($"Неизвестный аргумент `{arg}`.");
            }
        }

        return new HostOptions(feedDirectory, feedUrl, autoLoad, showHelp, string.Empty);
    }

    private static HostOptions Invalid(string message) =>
        new(RepositoryPaths.DefaultPluginFeedDirectory(), null, false, false, message);
}
