# Test_NET_Assembly_Link

Тестовый фундамент для подключения сторонних .NET библиотек в реальном времени.

Решение собрано на .NET 10 и состоит из нескольких проектов:

- `src/PluginHost` - основной процесс с консольным UI. На старте он не знает о конкретных плагинах и не ссылается на их проекты.
- `src/DynamicPlugin.Contracts` - общий контракт между хостом и динамическими библиотеками.
- `src/Plugins/GreetingPlugin` - первая динамическая библиотека с собственным UI модулем.
- `src/Plugins/TimePlugin` - вторая динамическая библиотека с собственным UI модулем.
- `tests/PluginHost.Tests` - самодостаточные проверки без внешнего тестового фреймворка.

## Как запустить

Нужен .NET SDK 10.0.

Собрать решение и подготовить внешний feed плагинов:

```bash
dotnet build Test_NET_Assembly_Link.slnx
```

После сборки MSBuild копирует динамические библиотеки в:

```text
artifacts/plugin-feed/
```

Запустить хост в автоматическом режиме:

```bash
dotnet run --project src/PluginHost -- --auto
```

Запустить интерактивный режим:

```bash
dotnet run --project src/PluginHost
```

В интерактивном режиме команда `load` имитирует скачивание: хост читает `.plugin.dll` файлы из feed-каталога в `byte[]` и загружает сборки из памяти через отдельный `AssemblyLoadContext`.

Запустить проверки:

```bash
dotnet run --project tests/PluginHost.Tests
```

## Важная логика

Хост ссылается только на `DynamicPlugin.Contracts`. Проекты `GreetingPlugin` и `TimePlugin` не подключены к `PluginHost` как ссылки проекта, поэтому конкретные UI модули отсутствуют рядом с хостом и появляются только после загрузки пакетов из `artifacts/plugin-feed`.

Подробный пошаговый план развития находится в [docs/implementation-plan.md](docs/implementation-plan.md).
