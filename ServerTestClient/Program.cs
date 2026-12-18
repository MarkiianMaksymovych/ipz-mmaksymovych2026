using System.Text;
using System.Text.Json;
using CarSeatShop;

// Тестовий консольний клієнт для перевірки API сервера (лабораторна №3).
// Запуск:  ServerTestClient.exe          — демонстраційний сценарій
//          ServerTestClient.exe olena    — сценарій з логіном olena
//          ServerTestClient.exe --test   — автоматичні тести системи (лабораторна №4)
//          ServerTestClient.exe -i       — інтерактивний режим: КОМАНДА {json}

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;

if (args.Contains("--test"))
{
    Environment.ExitCode = await Tests.RunAll();
    return;
}

if (args.Contains("-i"))
{
    Console.WriteLine("Формат: КОМАНДА {json-дані}. Порожній рядок — вихід.");
    while (true)
    {
        Console.Write("> ");
        var line = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(line)) break;
        var sp = line.IndexOf(' ');
        var cmd = sp < 0 ? line : line[..sp];
        object? data = sp < 0 ? null : JsonSerializer.Deserialize<JsonElement>(line[(sp + 1)..]);
        await Send(cmd, data);
    }
    return;
}

// логін можна передати аргументом, інакше генерується унікальний
var login = args.FirstOrDefault(a => !a.StartsWith("-")) ?? "test" + DateTime.Now.ToString("HHmmss");

await Send("PING");
await Send("REGISTER", new { login, password = "qwerty", firstName = "Олена", lastName = "Коваль", email = "olena@gmail.com", phone = "+380671234567" });
await Send("REGISTER", new { login, password = "qwerty", firstName = "Олена", lastName = "Коваль" }); // повторний логін
await Send("LOGIN", new { login, password = "wrong" });
var auth = await Send("LOGIN", new { login, password = "qwerty" });
ServerConnection.Token = auth?.Data.GetProperty("token").GetString();

await Send("GET_SEATS", new { brand = "Cybex", onlyIsofix = true, minPrice = 0, maxPrice = 20000 });
await Send("GET_SEATS", new { group = "0+ (до 13 кг)", maxPrice = 1000 });
await Send("GET_SEAT", new { id = 4 });
await Send("CREATE_ORDER", new
{
    items = new[] { new { seatId = 4, quantity = 2 }, new { seatId = 5, quantity = 1 } },
    delivery = "Нова пошта", payment = "Накладений платіж",
    address = "м. Львів, відділення №12", phone = "+380671234567"
});
await Send("CREATE_ORDER", new
{
    items = new[] { new { seatId = 2, quantity = 50 } },
    delivery = "Самовивіз", payment = "Карткою онлайн", address = "м. Львів", phone = "+380671234567"
});
await Send("GET_ORDERS");
await Send("SAVE_SEAT", new { name = "Test", brand = "X", group = "1", price = 100, stock = 1 }); // не адмін
await Send("UNKNOWN_CMD");

static async Task<ServerResponse?> Send(string command, object? data = null)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine($"==> {command} {(data == null ? "" : JsonSerializer.Serialize(data, ServerConnection.Json))}");
    try
    {
        var r = await ServerConnection.SendAsync(command, data);
        Console.ForegroundColor = r.IsOk ? ConsoleColor.Green : ConsoleColor.Magenta;
        var d = r.Data.ValueKind == JsonValueKind.Undefined ? "" : " " + Shorten(r.Data.GetRawText());
        Console.WriteLine($"<== {r.Status}: {r.Message}{d}");
        return r;
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("<== Збій зв'язку: " + ex.Message);
        return null;
    }
    finally
    {
        Console.ResetColor();
        Console.WriteLine();
    }
}

static string Shorten(string s) => s.Length <= 300 ? s : s[..297] + "...";
