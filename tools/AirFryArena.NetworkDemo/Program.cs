using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AirFryArena.Network.Protocol;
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
            lifetime.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
            return options.Mode == "host"
                ? await RunHostAsync(options, lifetime.Token)
                : await RunClientAsync(options, lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine(canceledByUser ? "Демонстрация остановлена." : "Истекло время ожидания.");
            return canceledByUser ? 0 : 2;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or SocketException)
        {
            Console.Error.WriteLine("Ошибка: " + exception.Message);
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
        }
    }

    private static async Task<int> RunHostAsync(DemoOptions options, CancellationToken token)
    {
        await using var listener = TcpMessageListener.Start(IPAddress.Parse(options.BindAddress), options.Port);
        Console.WriteLine($"Ожидаем клиента: {listener.LocalEndPoint}");
        await using var connection = await listener.AcceptAsync(token);
        Console.WriteLine($"Соединение установлено: {connection.RemoteEndPoint}");
        var first = await connection.ReceiveAsync(token);
        if (first is null)
        {
            Console.WriteLine("Клиент отключился до представления.");
            return 0;
        }
        if (first.Message is not ClientHello hello)
        {
            await connection.SendAsync(
                new ProtocolError(ProtocolErrorCode.UnexpectedMessage, "Первое сообщение должно быть clientHello."), token);
            return 1;
        }
        var sessionId = Guid.NewGuid();
        var playerId = Guid.NewGuid();
        await connection.SendAsync(new ServerHello(sessionId, playerId, Guid.NewGuid(), options.Name), token);
        Console.WriteLine($"Клиент: {hello.PlayerName}; сессия: {sessionId}");
        while (await connection.ReceiveAsync(token) is { } envelope)
        {
            switch (envelope.Message)
            {
                case PlayerReady ready:
                    Console.WriteLine(ready.IsReady ? "Клиент подтвердил готовность." : "Клиент снял готовность.");
                    break;
                case Ping ping:
                    await connection.SendAsync(new Pong(ping.PingId), token);
                    Console.WriteLine($"Ping принят, Pong отправлен: {ping.PingId}");
                    break;
                default:
                    await connection.SendAsync(new ProtocolError(
                        ProtocolErrorCode.UnsupportedMessage,
                        "Игровая обработка будет подключена на следующем этапе.", envelope.MessageId), token);
                    break;
            }
        }
        Console.WriteLine("Клиент отключился. Демонстрация завершена.");
        return 0;
    }

    private static async Task<int> RunClientAsync(DemoOptions options, CancellationToken token)
    {
        await using var connection = await TcpMessageConnection.ConnectAsync(options.Host, options.Port, token);
        await connection.SendAsync(new ClientHello(options.Name), token);
        var answer = await connection.ReceiveAsync(token);
        if (answer?.Message is not ServerHello hello)
            throw new ProtocolException("Ведущий не подтвердил подключение.");
        Console.WriteLine($"Подключены к {hello.HostName}; игрок: {hello.PlayerId}; сессия: {hello.SessionId}");
        await connection.SendAsync(new PlayerReady(true), token);
        for (var number = 1; number <= options.Count; number++)
        {
            var pingId = Guid.NewGuid();
            var timer = Stopwatch.StartNew();
            await connection.SendAsync(new Ping(pingId), token);
            var reply = await connection.ReceiveAsync(token);
            if (reply?.Message is not Pong pong || pong.PingId != pingId)
                throw new ProtocolException("Вместо ожидаемого Pong получен другой ответ.");
            Console.WriteLine($"Ответ {number}/{options.Count}: Pong, {timer.Elapsed.TotalMilliseconds:F1} мс");
            if (number < options.Count)
                await Task.Delay(100, token);
        }
        Console.WriteLine("Обмен сообщениями успешно завершен.");
        return 0;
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
              --count 3              Число проверочных Ping у client, от 1 до 20.
              --timeout-seconds 60   Общее время ожидания. Ctrl+C завершает программу.
            """);
    }

    private sealed record DemoOptions(
        string Mode, string Host, string BindAddress, int Port,
        string Name, int Count, int TimeoutSeconds)
    {
        public static DemoOptions Parse(string[] args)
        {
            var mode = args[0];
            if (mode is not ("host" or "client"))
                throw new ArgumentException("Выберите режим host или client.");
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var allowed = mode == "host"
                ? new[] { "--port", "--bind", "--name", "--timeout-seconds" }
                : new[] { "--port", "--host", "--name", "--count", "--timeout-seconds" };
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
                name, Number("--count", 3, 1, 20),
                Number("--timeout-seconds", 60, 1, 300));
        }
    }
}
