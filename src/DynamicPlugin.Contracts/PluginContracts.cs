namespace DynamicPlugin.Contracts;

public interface IPlugin : IDisposable
{
    string Id { get; }

    string DisplayName { get; }

    bool IsReady { get; }

    ValueTask ConnectAsync(CancellationToken cancellationToken = default);
}

public interface IRealtimePlugin : IPlugin
{

    string Description { get; }

    IPluginUiModule CreateUiModule();
}

public interface IPluginUiModule
{
    UiSurface Render();

    PluginCommandResult Execute(string command);
}

public sealed record UiSurface(
    string Title,
    string Summary,
    IReadOnlyList<UiRow> Rows,
    IReadOnlyList<UiCommand> Commands);

public sealed record UiRow(string Label, string Value);

public sealed record UiCommand(string Name, string Caption);

public sealed record PluginCommandResult(bool Success, string Message)
{
    public static PluginCommandResult Ok(string message) => new(true, message);

    public static PluginCommandResult UnknownCommand(string command) =>
        new(false, $"Команда `{command}` не поддерживается этим модулем.");
}
