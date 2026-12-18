using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CarSeatShopServer
{
    /// <summary>
    /// Серверна частина інтернет-магазину автокрісел.
    /// Приймає TCP-з'єднання клієнтів, обробляє запити та працює з БД.
    /// Запуск: CarSeatShopServer.exe [порт] [--reset] (порт за замовчуванням 8888;
    /// --reset створює базу заново з демонстраційними даними)
    /// </summary>
    internal class Program
    {
        private const int DefaultPort = 8888;
        private const int MaxPacketSize = 64 * 1024;

        private static Database _db = null!;
        private static int _clientCounter;
        private static readonly object ConsoleLock = new();

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            Console.Title = "CarSeatShop Server";

            int port = DefaultPort;
            foreach (var a in args)
                if (int.TryParse(a, out var p)) port = p;
            var dbFile = Path.Combine(AppContext.BaseDirectory, "carseatshop.db");

            // --reset: видалити базу і створити заново з демонстраційними даними
            if (args.Contains("--reset") && File.Exists(dbFile))
            {
                File.Delete(dbFile);
                Log(ConsoleColor.Yellow, "Стару базу даних видалено (--reset)");
            }

            try
            {
                _db = new Database(dbFile);
                _db.Initialize();
                Log(ConsoleColor.Green, "База даних відкрита: " + Path.GetFileName(_db.FileName));
            }
            catch (Exception ex)
            {
                Log(ConsoleColor.Red, "Не вдалося відкрити базу даних: " + ex.Message);
                return;
            }

            var listener = new TcpListener(IPAddress.Any, port);
            try
            {
                listener.Start();
            }
            catch (SocketException ex)
            {
                Log(ConsoleColor.Red, "Не вдалося запустити сервер на порту " + port + ": " + ex.Message);
                return;
            }

            Log(ConsoleColor.Cyan, "Сервер запущено на порту " + port);
            Separator();
            Log(ConsoleColor.Cyan, "Очікування з'єднань...");

            // нескінченний цикл: кожного клієнта обробляємо в окремому потоці
            while (true)
            {
                var client = listener.AcceptTcpClient();
                int number = Interlocked.Increment(ref _clientCounter);
                var thread = new Thread(() => ProcessingRequest(client, number)) { IsBackground = true };
                thread.Start();
            }
        }

        /// <summary>
        /// Обробка одного з'єднання: клієнт надсилає один або кілька пакетів (рядків JSON),
        /// на кожен сервер повертає відповідь.
        /// </summary>
        private static void ProcessingRequest(TcpClient client, int number)
        {
            string endpoint = client.Client.RemoteEndPoint?.ToString() ?? "?";
            var handler = new RequestHandler(_db);

            using (client)
            {
                client.ReceiveTimeout = 30000; // неактивне з'єднання закривається через 30 с
                var stream = client.GetStream();
                var reader = new StreamReader(stream, new UTF8Encoding(false));
                var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };

                Log(ConsoleColor.Yellow, $"З'єднання #{number} з {endpoint} встановлено");

                try
                {
                    string? line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (line.Length == 0) continue;
                        var response = ProcessPacket(line, number, endpoint, handler);
                        writer.WriteLine(JsonSerializer.Serialize(response, Protocol.Json));
                    }
                }
                catch (IOException)
                {
                    // клієнт розірвав з'єднання або минув тайм-аут
                }
                catch (Exception ex)
                {
                    Log(ConsoleColor.Red, $"#{number}: помилка з'єднання: {ex.Message}");
                }

                Log(ConsoleColor.DarkYellow, $"З'єднання #{number} закрито");
                Separator();
            }
        }

        private static Response ProcessPacket(string packet, int number, string endpoint, RequestHandler handler)
        {
            Log(ConsoleColor.Gray, $"#{number} <- {Shorten(MaskPassword(packet))}");

            // 1. Перевірка цілісності та декодування пакета
            if (packet.Length > MaxPacketSize)
                return Fail(number, endpoint, "?", "Пакет перевищує допустимий розмір");

            Request? req;
            try
            {
                req = JsonSerializer.Deserialize<Request>(packet, Protocol.Json);
            }
            catch (JsonException)
            {
                return Fail(number, endpoint, "?", "Пошкоджений пакет: некоректний JSON");
            }
            if (req == null || string.IsNullOrWhiteSpace(req.Command))
                return Fail(number, endpoint, "?", "Пошкоджений пакет: не вказано команду");

            // 2. Обробка запиту
            Response resp;
            try
            {
                resp = handler.Handle(req);
            }
            catch (Exception ex)
            {
                _db.WriteLog("ERROR", endpoint, req.Command, ex.ToString());
                Log(ConsoleColor.Red, $"#{number}: помилка обробки {req.Command}: {ex.Message}");
                return Response.Error("Внутрішня помилка сервера");
            }

            // 3. Журналювання та відправка відповіді
            _db.WriteLog(resp.Status == "OK" ? "INFO" : "WARN", endpoint, req.Command, resp.Message);
            Log(resp.Status == "OK" ? ConsoleColor.Green : ConsoleColor.Magenta,
                $"#{number} -> {req.Command}: {resp.Status} ({resp.Message})");
            return resp;
        }

        private static Response Fail(int number, string endpoint, string command, string message)
        {
            _db.WriteLog("ERROR", endpoint, command, message);
            Log(ConsoleColor.Red, $"#{number}: {message}");
            return Response.Error(message);
        }

        // пароль не виводимо в консоль
        private static string MaskPassword(string packet) =>
            System.Text.RegularExpressions.Regex.Replace(packet, "(\"password\"\\s*:\\s*\")[^\"]*\"", "$1***\"",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static string Shorten(string s) => s.Length <= 160 ? s : s.Substring(0, 157) + "...";

        private static void Separator() => Log(ConsoleColor.DarkGray, new string('-', 70), false);

        private static void Log(ConsoleColor color, string text, bool time = true)
        {
            lock (ConsoleLock)
            {
                Console.ForegroundColor = color;
                Console.WriteLine(time ? $"[{DateTime.Now:HH:mm:ss}] {text}" : text);
                Console.ResetColor();
            }
        }
    }
}
