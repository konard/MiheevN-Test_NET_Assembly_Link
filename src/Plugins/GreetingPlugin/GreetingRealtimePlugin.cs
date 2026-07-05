using System.Globalization;
using DynamicPlugin.Contracts;

namespace GreetingPlugin;

public sealed class GreetingRealtimePlugin : IRealtimePlugin
{
    public string Id => "greeting";

    public string DisplayName => "Приветствие";

    public string Description => "Демонстрационный UI модуль приветствия, который появляется только после загрузки библиотеки.";

    public IPluginUiModule CreateUiModule() => new GreetingUiModule();
}

internal sealed class GreetingUiModule : IPluginUiModule
{
    private int _renderCount;

    public UiSurface Render()
    {
        _renderCount++;

        return new UiSurface(
            "Модуль приветствия",
            "Этот экран создан внутри GreetingPlugin и отсутствует в основном процессе до подключения.",
            new[]
            {
                new UiRow("Сообщение", "Здравствуйте из динамически загруженной библиотеки."),
                new UiRow("Счетчик рендера", _renderCount.ToString(CultureInfo.InvariantCulture))
            },
            new[]
            {
                new UiCommand("refresh", "Обновить приветствие"),
                new UiCommand("reset", "Сбросить внутренний счетчик")
            });
    }

    public PluginCommandResult Execute(string command)
    {
        switch (command)
        {
            case "refresh":
                return PluginCommandResult.Ok("Приветствие обновлено.");

            case "reset":
                _renderCount = 0;
                return PluginCommandResult.Ok("Счетчик приветствия сброшен.");

            default:
                return PluginCommandResult.UnknownCommand(command);
        }
    }
}
