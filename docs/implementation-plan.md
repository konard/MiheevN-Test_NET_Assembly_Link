# План реализации

Этот файл устроен так, чтобы следующий исполнитель мог взять отдельный шаг и выполнить его без перепроектирования всего решения.

## Шаг 1. Базовая структура решения

Статус: сделано.

Цель: создать .NET 10 решение с основным процессом, общими контрактами и двумя динамическими библиотеками.

Файлы:

- `Test_NET_Assembly_Link.slnx`
- `src/PluginHost`
- `src/DynamicPlugin.Contracts`
- `src/Plugins/GreetingPlugin`
- `src/Plugins/TimePlugin`

Проверка:

```bash
dotnet build Test_NET_Assembly_Link.slnx
```

## Шаг 2. Контракт между хостом и библиотеками

Статус: сделано.

Цель: зафиксировать минимальный API, через который хост может работать с неизвестными заранее библиотеками.

Файлы:

- `src/DynamicPlugin.Contracts/PluginContracts.cs`

Проверка:

- В контракте есть `IRealtimePlugin`.
- В контракте есть `IPluginUiModule`.
- UI модуль возвращает `UiSurface` со строками и командами.

## Шаг 3. Подготовка внешнего feed-каталога

Статус: сделано.

Цель: после сборки складывать плагины не рядом с хостом, а в отдельный каталог, который имитирует внешний источник загрузки.

Файлы:

- `Directory.Build.targets`
- `src/Plugins/GreetingPlugin/GreetingPlugin.csproj`
- `src/Plugins/TimePlugin/TimePlugin.csproj`

Проверка:

```bash
dotnet build Test_NET_Assembly_Link.slnx
find artifacts/plugin-feed -maxdepth 1 -type f
```

Ожидаемые файлы:

- `GreetingPlugin.plugin.dll`
- `TimePlugin.plugin.dll`

## Шаг 4. Загрузка библиотек из памяти

Статус: сделано.

Цель: читать пакеты плагинов в `byte[]` и подключать их через `AssemblyLoadContext.LoadFromStream`, не используя ссылку на конкретный проект плагина.

Файлы:

- `src/PluginHost/FilePluginPackageSource.cs`
- `src/PluginHost/InMemoryPluginLoadContext.cs`
- `src/PluginHost/InMemoryPluginLoader.cs`
- `src/PluginHost/PluginCatalog.cs`

Проверка:

```bash
dotnet run --project src/PluginHost -- --auto
```

В выводе должно быть `Загружено модулей: 2`.

## Шаг 5. UI модули внутри библиотек

Статус: сделано.

Цель: каждая динамическая библиотека содержит собственный UI модуль, который отсутствует в хосте до подключения.

Файлы:

- `src/Plugins/GreetingPlugin/GreetingRealtimePlugin.cs`
- `src/Plugins/TimePlugin/TimeRealtimePlugin.cs`

Проверка:

```bash
dotnet run --project tests/PluginHost.Tests
```

Тест должен подтвердить, что оба UI модуля возвращают строки и команды.

## Шаг 6. Реальная загрузка вместо локальной имитации

Статус: сделано.

Цель: заменить файловый feed на источник, который может скачивать пакеты по HTTP или из другого удаленного хранилища.

Что сделать:

1. `HttpPluginPackageSource` читает JSON-индекс и скачивает указанные пакеты.
2. Интерфейс `IPluginPackageSource` остался неизменным.
3. Параметр `--feed-url` выбирает удаленный источник и не может использоваться
   одновременно с `--feed`.
4. Автоматическая проверка использует тестовый HTTP handler и подтверждает URL
   запросов и точное содержимое полученных пакетов.

Формат индекса и ограничения описаны в
[`docs/architecture.md`](architecture.md#формат-http-feed).

Проверка:

```bash
dotnet run --project tests/PluginHost.Tests
```

## Шаг 7. Манифесты пакетов

Статус: следующий шаг.

Цель: добавить рядом с каждым пакетом метаданные: идентификатор, версию, имя, описание, контрольную сумму и список зависимостей.

Что сделать:

1. Ввести модель `PluginManifest`.
2. Генерировать манифест при сборке плагина.
3. Проверять контрольную сумму перед загрузкой сборки.
4. Показывать версию и описание в UI хоста.

Проверка:

```bash
dotnet run --project src/PluginHost -- --auto
```

## Шаг 8. Горячее обновление и выгрузка

Статус: сделано.

Цель: разрешить хосту пере-скачивать библиотеку и заменять UI модуль без перезапуска процесса.

Что сделать:

1. Команда `load` сначала загружает и проверяет полный новый набор, а затем атомарно заменяет старый.
2. Команда `unload <plugin-id>` отключает отдельный плагин, `unload-all` — все плагины.
3. `LoadedPlugin.Dispose` освобождает UI-модуль и экземпляр плагина, удаляет сильные ссылки и вызывает `AssemblyLoadContext.Unload()`.
4. Автоматические проверки подтверждают сборку collectible-контекста и сохранение рабочих плагинов при ошибке обновления.

Проверка:

```bash
dotnet run --project tests/PluginHost.Tests
```

## Шаг 9. Более полноценный GUI

Статус: следующий шаг.

Цель: заменить текущий консольный UI на простой графический слой, сохранив динамический контракт модулей.

Что сделать:

1. Выбрать UI стек, совместимый с целевой ОС.
2. Оставить `IPluginUiModule` как границу между хостом и библиотеками.
3. Добавить адаптер из `UiSurface` в реальные контролы GUI.
4. Сохранить консольный режим как быстрый smoke test.

Проверка:

```bash
dotnet build Test_NET_Assembly_Link.slnx
dotnet run --project tests/PluginHost.Tests
```
