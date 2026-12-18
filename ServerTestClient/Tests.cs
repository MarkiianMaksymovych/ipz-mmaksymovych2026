using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using CarSeatShop;

/// <summary>
/// Автоматичні тестові процедури для системи (лабораторна №4).
/// Кожен тест надсилає на сервер реальні запити і перевіряє відповіді та зміни в БД.
/// </summary>
public static class Tests
{
    private static int _passed, _failed;
    private static readonly string Suffix = DateTime.Now.ToString("HHmmss");

    private sealed class TestFailed : Exception { public TestFailed(string m) : base(m) { } }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new TestFailed(message);
    }

    private static async Task Run(string id, string name, Func<Task<string>> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var details = await body();
            _passed++;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write($"[PASS] ");
            Console.ResetColor();
            Console.WriteLine($"{id} {name} ({sw.ElapsedMilliseconds} мс)");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("       " + details);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.Write($"[FAIL] ");
            Console.ResetColor();
            Console.WriteLine($"{id} {name}");
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("       " + ex.Message);
        }
        finally
        {
            Console.ResetColor();
        }
    }

    private static Task<ServerResponse> Send(string command, object? data = null) =>
        ServerConnection.SendAsync(command, data);

    private static List<CarSeatJson> Seats(ServerResponse r) =>
        r.Data.Deserialize<List<CarSeatJson>>(ServerConnection.Json) ?? new();

    private static async Task<CarSeatJson> GetSeat(int id)
    {
        var r = await Send("GET_SEAT", new { id });
        Check(r.IsOk, "GET_SEAT " + id + ": " + r.Message);
        return r.Data.Deserialize<CarSeatJson>(ServerConnection.Json)!;
    }

    private static async Task<string> Login(string login, string password)
    {
        var r = await Send("LOGIN", new { login, password });
        Check(r.IsOk, "вхід " + login + ": " + r.Message);
        return r.Data.GetProperty("token").GetString()!;
    }

    public class CarSeatJson
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Brand { get; set; } = "";
        public bool Isofix { get; set; }
        public decimal Price { get; set; }
        public int Stock { get; set; }
    }

    public class OrderJson
    {
        public int Id { get; set; }
        public string Status { get; set; } = "";
        public decimal Total { get; set; }
        public string CustomerLogin { get; set; } = "";
        public List<JsonElement> Items { get; set; } = new();
    }

    public static async Task<int> RunAll()
    {
        Console.WriteLine($"Тестування системи CarSeatShop, сервер {ServerConnection.Host}:{ServerConnection.Port}");
        Console.WriteLine(new string('=', 78));

        string login = "tester" + Suffix, password = "test1234";
        string? token = null, adminToken = null;
        int orderId = 0, newSeatId = 0;

        await Run("T01", "Перевірка зв'язку з сервером (PING)", async () =>
        {
            var r = await Send("PING");
            Check(r.IsOk && r.Message == "PONG", "очікувалось PONG, отримано: " + r.Message);
            return "Сервер відповів PONG";
        });

        await Run("T02", "Реєстрація нового покупця", async () =>
        {
            var r = await Send("REGISTER", new { login, password, firstName = "Тест", lastName = "Тестович",
                email = "test@example.com", phone = "+380930000000" });
            Check(r.IsOk, r.Message);
            return $"{r.Message}, логін {login}, userId = {r.Data.GetProperty("userId").GetInt32()}";
        });

        await Run("T03", "Повторна реєстрація з зайнятим логіном відхиляється", async () =>
        {
            var r = await Send("REGISTER", new { login, password, firstName = "Інший", lastName = "Користувач" });
            Check(!r.IsOk && r.Message.Contains("зайнятий"), "очікувалась відмова, отримано: " + r.Status + " " + r.Message);
            return "Відповідь сервера: " + r.Message;
        });

        await Run("T04", "Реєстрація з неповними даними / коротким паролем відхиляється", async () =>
        {
            var r1 = await Send("REGISTER", new { login = "x" + Suffix, password = "12", firstName = "А", lastName = "Б" });
            var r2 = await Send("REGISTER", new { login = "y" + Suffix, password = "1234", firstName = "", lastName = "" });
            Check(!r1.IsOk && !r2.IsOk, "сервер прийняв некоректні дані");
            return $"«{r1.Message}»; «{r2.Message}»";
        });

        await Run("T05", "Вхід з неправильним паролем відхиляється", async () =>
        {
            var r = await Send("LOGIN", new { login, password = "wrong" });
            Check(!r.IsOk, "вхід з неправильним паролем пройшов");
            return "Відповідь сервера: " + r.Message;
        });

        await Run("T06", "Вхід з правильними даними повертає токен і роль", async () =>
        {
            var r = await Send("LOGIN", new { login, password });
            Check(r.IsOk, r.Message);
            token = r.Data.GetProperty("token").GetString();
            var role = r.Data.GetProperty("user").GetProperty("role").GetString();
            Check(!string.IsNullOrEmpty(token) && role == "customer", "немає токена або неправильна роль");
            return $"{r.Message} Роль: {role}, токен отримано ({token!.Length} символів)";
        });

        await Run("T07", "Каталог: усі товари, впорядковані за ціною", async () =>
        {
            var r = await Send("GET_SEATS", new { });
            var list = Seats(r);
            Check(r.IsOk && list.Count > 0, "каталог порожній");
            for (int i = 1; i < list.Count; i++)
                Check(list[i - 1].Price <= list[i].Price, "порушено сортування за ціною");
            return $"Отримано {list.Count} товарів, ціни від {list.First().Price} до {list.Last().Price} грн";
        });

        await Run("T08", "Пошук за брендом і ISOFIX", async () =>
        {
            var r = await Send("GET_SEATS", new { brand = "Cybex", onlyIsofix = true });
            var list = Seats(r);
            Check(r.IsOk && list.Count > 0, "нічого не знайдено");
            Check(list.All(s => s.Brand == "Cybex" && s.Isofix), "у результаті є товари, що не відповідають фільтру");
            return "Знайдено: " + string.Join(", ", list.Select(s => s.Brand + " " + s.Name));
        });

        await Run("T09", "Пошук без результатів і некоректний діапазон цін", async () =>
        {
            var r1 = await Send("GET_SEATS", new { minPrice = 100000, maxPrice = 200000 });
            var r2 = await Send("GET_SEATS", new { minPrice = 5000, maxPrice = 1000 });
            Check(r1.IsOk && Seats(r1).Count == 0, "очікувався порожній список");
            Check(!r2.IsOk, "сервер прийняв мінімальну ціну, більшу за максимальну");
            return $"«{r1.Message}»; «{r2.Message}»";
        });

        await Run("T10", "Оформлення замовлення без авторизації відхиляється", async () =>
        {
            ServerConnection.Token = null;
            var r = await Send("CREATE_ORDER", new { items = new[] { new { seatId = 1, quantity = 1 } },
                delivery = "Нова пошта", payment = "Карткою онлайн", address = "Львів", phone = "+380930000000" });
            Check(!r.IsOk && r.Message.Contains("авторизац"), "замовлення без входу прийнято");
            return "Відповідь сервера: " + r.Message;
        });

        await Run("T11", "Оформлення замовлення зменшує залишок на складі", async () =>
        {
            ServerConnection.Token = token;
            var list = Seats(await Send("GET_SEATS", new { }));
            var seat = list.First(s => s.Stock >= 2);
            var r = await Send("CREATE_ORDER", new
            {
                items = new[] { new { seatId = seat.Id, quantity = 2 } },
                delivery = "Нова пошта", payment = "Накладений платіж",
                address = "м. Львів, відділення №1", phone = "+380930000000"
            });
            Check(r.IsOk, r.Message);
            orderId = r.Data.GetProperty("orderId").GetInt32();
            var total = r.Data.GetProperty("total").GetDecimal();
            var after = await GetSeat(seat.Id);
            Check(total == seat.Price * 2, $"сума {total} ≠ {seat.Price * 2}");
            Check(after.Stock == seat.Stock - 2, $"залишок {after.Stock}, очікувалось {seat.Stock - 2}");
            return $"{r.Message}: 2 × {seat.Name} = {total} грн; залишок {seat.Stock} → {after.Stock}";
        });

        await Run("T12", "Замовлення понад наявну кількість відхиляється, залишок не змінюється", async () =>
        {
            var before = await GetSeat(1);
            var r = await Send("CREATE_ORDER", new
            {
                items = new[] { new { seatId = 1, quantity = before.Stock + 100 } },
                delivery = "Самовивіз", payment = "Карткою онлайн", address = "м. Львів", phone = "+380930000000"
            });
            var after = await GetSeat(1);
            Check(!r.IsOk, "замовлення прийнято");
            Check(after.Stock == before.Stock, "залишок змінився після відхиленого замовлення");
            return $"«{r.Message}», залишок {after.Stock} без змін";
        });

        await Run("T13", "Історія замовлень покупця містить нове замовлення", async () =>
        {
            var r = await Send("GET_ORDERS");
            var orders = r.Data.Deserialize<List<OrderJson>>(ServerConnection.Json)!;
            var o = orders.FirstOrDefault(x => x.Id == orderId);
            Check(r.IsOk && o != null, "замовлення №" + orderId + " відсутнє в історії");
            Check(o!.Status == "Нове" && o.Items.Count == 1, "неправильний статус або позиції");
            return $"Замовлення №{o.Id}: статус «{o.Status}», сума {o.Total} грн, позицій: {o.Items.Count}";
        });

        await Run("T14", "Скасування нового замовлення повертає товар на склад", async () =>
        {
            var orders = (await Send("GET_ORDERS")).Data.Deserialize<List<OrderJson>>(ServerConnection.Json)!;
            var seatId = orders.First(x => x.Id == orderId).Items[0].GetProperty("seatId").GetInt32();
            var before = await GetSeat(seatId);
            var r = await Send("CANCEL_ORDER", new { id = orderId });
            var after = await GetSeat(seatId);
            var again = await Send("CANCEL_ORDER", new { id = orderId });
            Check(r.IsOk, r.Message);
            Check(after.Stock == before.Stock + 2, $"залишок {after.Stock}, очікувалось {before.Stock + 2}");
            Check(!again.IsOk, "повторне скасування дозволено");
            return $"{r.Message}; залишок {before.Stock} → {after.Stock}; повторно: «{again.Message}»";
        });

        await Run("T15", "Покупець не має доступу до функцій адміністратора", async () =>
        {
            var r1 = await Send("SAVE_SEAT", new { name = "Hack", brand = "X", group = "1 (9–18 кг)", price = 1, stock = 1 });
            var r2 = await Send("GET_ALL_ORDERS");
            Check(!r1.IsOk && !r2.IsOk, "покупець виконав дію адміністратора");
            return $"SAVE_SEAT: «{r1.Message}»; GET_ALL_ORDERS: «{r2.Message}»";
        });

        await Run("T16", "Адміністратор додає новий товар", async () =>
        {
            adminToken = await Login("admin", "admin123");
            ServerConnection.Token = adminToken;
            var r = await Send("SAVE_SEAT", new { id = 0, name = "Test Seat " + Suffix, brand = "TestBrand",
                group = "1 (9–18 кг)", isofix = true, price = 4999, stock = 3, description = "Тестовий товар" });
            Check(r.IsOk, r.Message);
            newSeatId = r.Data.GetProperty("id").GetInt32();
            var found = Seats(await Send("GET_SEATS", new { brand = "TestBrand" })).Any(s => s.Id == newSeatId);
            Check(found, "новий товар не з'явився в каталозі");
            return $"{r.Message}, Id = {newSeatId}, товар є в каталозі";
        });

        await Run("T17", "Адміністратор змінює ціну і залишок товару", async () =>
        {
            var r = await Send("SAVE_SEAT", new { id = newSeatId, name = "Test Seat " + Suffix, brand = "TestBrand",
                group = "1 (9–18 кг)", isofix = true, price = 5500, stock = 7, description = "Тестовий товар" });
            var s = await GetSeat(newSeatId);
            Check(r.IsOk && s.Price == 5500 && s.Stock == 7, "зміни не збережено");
            return $"{r.Message}: ціна {s.Price} грн, залишок {s.Stock} шт.";
        });

        await Run("T18", "Адміністратор вилучає товар з каталогу", async () =>
        {
            var r = await Send("DELETE_SEAT", new { id = newSeatId });
            var g = await Send("GET_SEAT", new { id = newSeatId });
            Check(r.IsOk && !g.IsOk, "товар залишився в каталозі");
            return $"{r.Message}; GET_SEAT: «{g.Message}»";
        });

        await Run("T19", "Адміністратор бачить усі замовлення і змінює статус", async () =>
        {
            var r = await Send("GET_ALL_ORDERS");
            var orders = r.Data.Deserialize<List<OrderJson>>(ServerConnection.Json)!;
            Check(r.IsOk && orders.Select(o => o.CustomerLogin).Distinct().Count() >= 2,
                  "у списку мають бути замовлення різних покупців");
            // окреме замовлення, щоб тест можна було повторювати на тій самій БД
            var created = await Send("CREATE_ORDER", new
            {
                items = new[] { new { seatId = 11, quantity = 1 } },
                delivery = "Самовивіз", payment = "Карткою онлайн", address = "м. Львів", phone = "+380930000000"
            });
            Check(created.IsOk, created.Message);
            var id = created.Data.GetProperty("orderId").GetInt32();
            var s = await Send("SET_ORDER_STATUS", new { orderId = id, status = "Підтверджене" });
            var bad = await Send("SET_ORDER_STATUS", new { orderId = id, status = "Невідомий" });
            var cancel = await Send("SET_ORDER_STATUS", new { orderId = id, status = "Скасоване" });
            var after = await Send("SET_ORDER_STATUS", new { orderId = id, status = "Виконане" });
            Check(s.IsOk && !bad.IsOk && cancel.IsOk && !after.IsOk, "некоректна зміна статусів");
            return $"Замовлень: {orders.Count}; {s.Message}; некоректний статус: «{bad.Message}»";
        });

        await Run("T20", "Пошкоджений пакет і невідома команда обробляються без збою сервера", async () =>
        {
            string raw;
            using (var c = new TcpClient(ServerConnection.Host, ServerConnection.Port))
            {
                var st = c.GetStream();
                var w = new StreamWriter(st, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
                await w.WriteLineAsync("{\"command\": LOGIN broken");
                raw = await new StreamReader(st, Encoding.UTF8).ReadLineAsync() ?? "";
            }
            var u = await Send("DROP_TABLE_USERS");
            var ping = await Send("PING");
            Check(raw.Contains("Пошкоджений пакет") && !u.IsOk && ping.IsOk, "сервер некоректно обробив помилку");
            return "Відповідь на пошкоджений пакет: " + raw + "; невідома команда: «" + u.Message + "»; сервер працює";
        });

        await Run("T21", "Клієнт повідомляє про недоступність сервера не пізніше ніж за 3 с", async () =>
        {
            var port = ServerConnection.Port;
            ServerConnection.Port = 1;   // на цьому порту сервер не працює
            var sw = Stopwatch.StartNew();
            Exception? error = null;
            try { await Send("PING"); } catch (Exception ex) { error = ex; }
            ServerConnection.Port = port;
            Check(error is SocketException or TimeoutException, "клієнт не згенерував помилку зв'язку");
            Check(sw.ElapsedMilliseconds <= 3500, "очікування тривало " + sw.ElapsedMilliseconds + " мс");
            return $"{error!.GetType().Name} через {sw.ElapsedMilliseconds} мс";
        });

        ServerConnection.Token = null;
        Console.WriteLine(new string('=', 78));
        Console.ForegroundColor = _failed == 0 ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine($"Усього тестів: {_passed + _failed}, успішно: {_passed}, з помилками: {_failed}");
        Console.ResetColor();
        return _failed == 0 ? 0 : 1;
    }
}
