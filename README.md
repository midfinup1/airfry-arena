# AirFry Arena

«Кулинарная битва» — учебная трехмерная игра для двух игроков по локальной сети.
Игроки готовят блюда в аэрогрилях и соревнуются по очкам за общий раунд.

## Текущая версия

Подготовлены структура решения, архитектура и первый этап сетевой части участника 5.
Работают рукопожатие, подтверждение готовности и Ping/Pong между двумя процессами.
Клиент Avalonia содержит стартовое окно с ViewModel на ReactiveUI.
Core, Simulation и Rendering пока являются каркасами для работы остальных участников.

Готовая игровая партия, приготовление и отображение модели в приложении относятся
к следующим задачам. Подготовленная модель аэрогриля уже лежит в assets/models.

## Стек

- .NET SDK 10.0.404, C# 14.
- Avalonia 12.2.1, XAML, MVVM.
- ReactiveUI.Avalonia 12.1.7.
- TCP, UTF-8 JSON, async/await из стандартной библиотеки .NET.
- Для будущей трехмерной сцены выбран OpenGL/OpenTK.

Версии пакетов закреплены в проектах и packages.lock.json.

## Запуск

Установите .NET SDK из global.json: https://dotnet.microsoft.com/download/dotnet/10.0.
Из корня репозитория:

    dotnet restore AirFryArena.sln --locked-mode
    dotnet build AirFryArena.sln -c Release --no-restore
    dotnet run --project src/AirFryArena.Client -c Release --no-build

На macOS/Linux можно использовать bash scripts/dotnet.sh вместо dotnet:
скрипт ищет обычный SDK, затем локальный SDK в .tools. Для этой рабочей копии
локальный SDK уже подготовлен.

## Проверка сетевой части

Первый терминал:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- host

Второй терминал:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- client --name Эдуард

Клиент получит три ответа Pong. Обе программы после обмена корректно завершают сеанс.
По умолчанию: 127.0.0.1:45454 и ожидание 60 секунд.

Короткие проверки протокола:

    dotnet test tests/AirFryArena.Network.Tests -c Release --no-build --no-restore

## Направления и ветки

| Участник | Модуль | Ветка |
|---|---|---|
| 1 | Core — правила, заказы, очки | work/game-logic |
| 2 | Simulation — приготовление | work/cooking |
| 3 | Rendering — трехмерная сцена | work/graphics |
| 4 | Client — интерфейс и ViewModel | work/interface |
| 5, Эдуард | Network — протокол и обмен | work/network |

Каждый работает в своей ветке. Готовые задачи проходят проверку и сливаются в main
через pull request с сохранением авторства. Коммиты — на русском, кратко и по факту.

## Документы

- [Архитектура и границы модулей](docs/architecture.md).
- [План трех этапов для пяти участников](docs/team-plan.md).
- [Правила работы и коммитов](docs/contributing.md).
- [Формат сетевого протокола](docs/network-protocol.md).
- [Первый этап участника 5: запуск и объяснение](docs/network-stage1.md).
- [Инструкции для агентов](AGENTS.md).
