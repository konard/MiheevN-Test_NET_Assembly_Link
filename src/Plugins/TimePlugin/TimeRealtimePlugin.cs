using DynamicPlugin.Contracts;

namespace TimePlugin;

public sealed class TimeRealtimePlugin : IRealtimePlugin
{
    private bool _isReady;

    public string Id => "time";

    public string DisplayName => "Время";

    public string Description => "Демонстрационный UI модуль времени, который подключается в реальном времени.";

    public bool IsReady => _isReady;

    public ValueTask ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _isReady = true;
        return ValueTask.CompletedTask;
    }

    public IPluginUiModule CreateUiModule() => new TimeUiModule();

    public void Dispose() => _isReady = false;
}

internal sealed class TimeUiModule : IPluginUiModule
{
    public UiSurface Render()
    {
        var now = DateTimeOffset.Now;
        var utcNow = now.ToUniversalTime();

        return new UiSurface(
            "Модуль времени",
            "Этот экран сформирован внутри TimePlugin после чтения сборки в память.",
            new[]
            {
                new UiRow("Локальное время", now.ToString("yyyy-MM-dd HH:mm:ss zzz")),
                new UiRow("UTC", utcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'")),
                new UiRow("Источник", "TimePlugin.plugin.dll")
            },
            new[]
            {
                new UiCommand("refresh", "Перечитать текущее время")
            });
    }

    public PluginCommandResult Execute(string command) =>
        command == "refresh"
            ? PluginCommandResult.Ok("Время обновлено.")
            : PluginCommandResult.UnknownCommand(command);
}
