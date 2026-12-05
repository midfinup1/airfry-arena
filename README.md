# AirFry Arena

Игра для двух игроков по локальной сети: готовим блюда в аэрогриле и соревнуемся по очкам.

C#, .NET 10, Avalonia, XAML, MVVM, ReactiveUI. Графика запланирована на OpenGL/OpenTK.
Сейчас готовы каркас приложения и сетевой обмен; игровая логика и графика еще в разработке.

## Запуск

Нужен .NET SDK 10.0.404.

    dotnet build AirFryArena.sln -c Release
    dotnet run --project src/AirFryArena.Client -c Release --no-build

## Сетевой обмен

В первом терминале:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- host

Во втором:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- client --name Эдуард

Адрес по умолчанию — 127.0.0.1:45454. Клиент подключается, представляет игрока и получает три ответа Pong.
Остановка — Ctrl+C. Остальные параметры: -- help.

## Работа в команде

| Модуль | Участник | Ветка |
|---|---|---|
| Core | 1 | work/game-logic |
| Simulation | 2 | work/cooking |
| Rendering | 3 | work/graphics |
| Client | 4 | work/interface |
| Network | 5 | work/network |

Работаем в своих ветках, готовые задачи сливаем в main через pull request.
Коммиты — на русском, кратко и по факту.

[Архитектура](docs/architecture.md) · [Протокол](docs/network-protocol.md)
