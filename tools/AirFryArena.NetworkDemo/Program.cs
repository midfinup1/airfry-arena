using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using AirFryArena.Network.Transport;

namespace AirFryArena.NetworkDemo;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
        {
            PrintHelp();
            return 0;
        }
        using var lifetime = new CancellationTokenSource();
        var canceledByUser = false;
        ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            canceledByUser = true;
            lifetime.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;
        try
        {
            var options = DemoOptions.Parse(args);
            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            waiting.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            await using var session = await ConnectAsync(options, waiting.Token);
            waiting.CancelAfter(Timeout.InfiniteTimeSpan);
            await PlayAsync(session, lifetime.Token);
            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine(canceledByUser ? "Демонстрация остановлена." : "Истекло время ожидания.");
            return canceledByUser ? 0 : 2;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or SocketException)
        {
            Console.Error.WriteLine(NetworkSession.DescribeError(exception));
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    private static async Task<NetworkSession> ConnectAsync(DemoOptions options, CancellationToken token)
    {
        if (options.Mode == "client")
            return await NetworkSession.JoinAsync(options.Host, options.Port, options.Name, token);

        await using var listener = TcpMessageListener.Start(IPAddress.Parse(options.BindAddress), options.Port);
        Console.WriteLine($"Ожидаем клиента: {listener.LocalEndPoint}");
        return await NetworkSession.HostAsync(listener, options.Name, new DemoRound(options.Seconds), token);
    }

    private static async Task PlayAsync(NetworkSession session, CancellationToken token)
    {
        var players = session.Players;
        Console.WriteLine($"{players.HostName} против {session.GuestName}. Сессия {players.SessionId}");
        Console.WriteLine("Введите + для готовности, - для отмены. Подтверждайте ввод Enter.");
        Console.WriteLine("1 — курица, 2 — картофель, 3 — брокколи. За верный продукт даётся очко.");
        (int Seconds, int Host, int Guest)? previous = null;
        session.Updated += message =>
        {
            switch (message)
            {
                case PlayerReady ready:
                    Console.WriteLine(ready.IsReady ? "Соперник готов." : "Соперник снял готовность.");
                    break;
                case ProtocolError error:
                    Console.WriteLine(error.Message);
                    break;
                case StateSnapshot snapshot:
                    var state = snapshot.State;
                    var seconds = (int)Math.Ceiling(state.RemainingMilliseconds / 1000.0);
                    var current = (seconds, state.Host.Score, state.Guest.Score);
                    if (previous == current)
                        break;
                    previous = current;
                    Console.WriteLine($"{seconds} с | {players.HostName} {state.Host.Score} — {state.Guest.Score} {session.GuestName}"
                        + $" | Ваш заказ: {(session.IsHost ? state.Host : state.Guest).Order}");
                    break;
            }
        };

        var game = session.RunAsync(token);
        while (!game.IsCompleted)
        {
            // Console.ReadLine может блокировать поток даже при асинхронном чтении.
            var line = Task.Run(Console.ReadLine, token);
            if (await Task.WhenAny(game, line) == game || game.IsCompleted)
                break;
            var input = (await line)?.Trim();
            if (input == null)
                break;
            try
            {
                switch (input)
                {
                    case "+" or "-":
                        await session.SetReadyAsync(input == "+", token);
                        Console.WriteLine(input == "+" ? "Готовность подтверждена." : "Готовность снята.");
                        break;
                    case "1" or "2" or "3":
                        await session.SubmitAsync(new PlayerAction(Guid.NewGuid(), PlayerActionKind.AddIngredient,
                            SlotIndex: 0, Ingredient: (IngredientKind)(input[0] - '1')), token);
                        break;
                    default:
                        Console.WriteLine("Введите +, -, 1, 2 или 3.");
                        break;
                }
            }
            catch (System.Threading.Channels.ChannelClosedException)
            {
                break;
            }
        }
        var result = await game;
        var winner = result.WinnerPlayerId == players.HostId ? players.HostName : session.GuestName;
        var outcome = result.IsDraw ? "Ничья" : $"Победил {winner}";
        Console.WriteLine($"{outcome}. Итог: {result.Scores[players.HostId]}:{result.Scores[players.PlayerId]}");
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Сетевая демонстрация AirFry Arena

            Первый терминал:
              dotnet run --project tools/AirFryArena.NetworkDemo -- host

            Второй терминал:
              dotnet run --project tools/AirFryArena.NetworkDemo -- client --name Эдуард

            Параметры:
              --port 45454           Порт. Для host можно 0: система выберет свободный.
              --bind 127.0.0.1        Адрес прослушивания host.
              --host 127.0.0.1        Адрес ведущего для client.
              --name Имя             Имя участника, до 32 символов.
              --seconds 30           Длительность раунда у host, от 3 до 300 секунд.
              --timeout-seconds 60   Ожидание подключения. Ctrl+C завершает программу.
            """);
    }

    private sealed record DemoOptions(
        string Mode, string Host, string BindAddress, int Port,
        string Name, int Seconds, int TimeoutSeconds)
    {
        public static DemoOptions Parse(string[] args)
        {
            var mode = args[0];
            if (mode is not ("host" or "client"))
                throw new ArgumentException("Выберите режим host или client.");
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var allowed = mode == "host"
                ? new[] { "--port", "--bind", "--name", "--seconds", "--timeout-seconds" }
                : new[] { "--port", "--host", "--name", "--timeout-seconds" };
            for (var index = 1; index < args.Length; index += 2)
            {
                if (!allowed.Contains(args[index]) || index + 1 >= args.Length
                    || !values.TryAdd(args[index], args[index + 1]))
                    throw new ArgumentException("Неизвестный, повторный или незаполненный параметр: " + args[index]);
            }
            string Value(string key, string fallback) => values.GetValueOrDefault(key, fallback);
            int Number(string key, int fallback, int minimum, int maximum)
            {
                var input = Value(key, fallback.ToString(CultureInfo.InvariantCulture));
                if (!int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                    || value < minimum || value > maximum)
                    throw new ArgumentException($"Параметр {key} должен быть от {minimum} до {maximum}.");
                return value;
            }
            var name = Value("--name", mode == "host" ? "Ведущий" : "Игрок").Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 32)
                throw new ArgumentException("Имя должно содержать от 1 до 32 символов.");
            var bind = Value("--bind", "127.0.0.1");
            if (!IPAddress.TryParse(bind, out _))
                throw new ArgumentException("--bind должен содержать IP-адрес.");
            return new DemoOptions(
                mode, Value("--host", "127.0.0.1"), bind,
                Number("--port", 45454, mode == "host" ? 0 : 1, 65535),
                name, Number("--seconds", 30, 3, 300),
                Number("--timeout-seconds", 60, 1, 300));
        }
    }
}
