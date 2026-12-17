# AirFry Arena

Игра для двух игроков по локальной сети: готовим блюда в аэрогриле и соревнуемся по очкам.

C#, .NET 10, Avalonia, XAML, MVVM, ReactiveUI. Графика запланирована на OpenGL/OpenTK.
Сетевой раунд пока запускается в консоли. В Avalonia есть стартовое окно.

## Запуск

Нужен .NET SDK 10.0.404.

    dotnet build AirFryArena.sln -c Release
    dotnet run --project src/AirFryArena.Client -c Release --no-build

## Сетевой демораунд

В первом терминале:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- host

Во втором:

    dotnet run --project tools/AirFryArena.NetworkDemo -c Release --no-build -- client --name Эдуард

В обоих терминалах введите `+` и нажмите Enter. За 30 секунд нужно набрать больше очков, чем соперник.
Введите номер продукта из своего заказа и нажмите Enter. Курица — 1, картофель — 2, брокколи — 3.
За верный выбор даётся очко. Приготовление пока не подключено.

По умолчанию оба процесса работают на одном компьютере (127.0.0.1, порт 45454).
Для игры по локальной сети добавьте к команде ведущего `--bind 192.168.1.10`,
к команде второго игрока `--host 192.168.1.10`. Подставьте локальный IP ведущего.
Выход — Ctrl+C. Для нового раунда запустите обе команды заново.

## Работа в команде

| Модуль | Участник | Ветка |
|---|---|---|
| Core | 1 | work/game-logic |
| Simulation | 2 | work/cooking |
| Rendering | 3 | work/graphics |
| Client | 4 | work/interface |
| Network | 5 | work/network |

[Архитектура](docs/architecture.md) · [Протокол](docs/network-protocol.md)
