using System.Collections.Concurrent;

namespace CarSeatShopServer
{
    /// <summary>
    /// API серверної частини: кожна команда клієнта обробляється окремою функцією.
    /// </summary>
    public class RequestHandler
    {
        private readonly Database _db;

        // Активні сесії: токен -> користувач (токен видається після LOGIN)
        private static readonly ConcurrentDictionary<string, UserDto> Sessions = new();

        public RequestHandler(Database db)
        {
            _db = db;
        }

        public Response Handle(Request req)
        {
            switch (req.Command.ToUpperInvariant())
            {
                case "PING":         return Ping();
                case "REGISTER":     return Register(req);
                case "LOGIN":        return Login(req);
                case "LOGOUT":       return Logout(req);
                case "GET_SEATS":    return GetSeats(req);
                case "GET_SEAT":     return GetSeat(req);
                case "CREATE_ORDER": return CreateOrder(req);
                case "GET_ORDERS":   return GetOrders(req);
                case "CANCEL_ORDER": return CancelOrder(req);
                case "GET_ALL_ORDERS":   return GetAllOrders(req);
                case "SET_ORDER_STATUS": return SetOrderStatus(req);
                case "SAVE_SEAT":    return SaveSeat(req);
                case "DELETE_SEAT":  return DeleteSeat(req);
                default:             return Response.Error("Невідома команда: " + req.Command);
            }
        }

        private UserDto? CurrentUser(Request req)
        {
            if (string.IsNullOrEmpty(req.Token)) return null;
            return Sessions.TryGetValue(req.Token, out var u) ? u : null;
        }

        // PING — перевірка зв'язку з сервером
        private Response Ping() => Response.Ok("PONG", new { serverTime = DateTime.Now.ToString("HH:mm:ss") });

        // REGISTER — реєстрація нового покупця
        private Response Register(Request req)
        {
            var d = req.DataAs<RegisterData>();
            if (d == null || string.IsNullOrWhiteSpace(d.Login) || string.IsNullOrEmpty(d.Password) ||
                string.IsNullOrWhiteSpace(d.FirstName) || string.IsNullOrWhiteSpace(d.LastName))
                return Response.Error("Не заповнені обов'язкові поля");
            if (d.Password.Length < 4)
                return Response.Error("Пароль має містити щонайменше 4 символи");
            if (_db.LoginExists(d.Login))
                return Response.Error("Логін «" + d.Login + "» уже зайнятий");

            var id = _db.RegisterUser(d);
            return Response.Ok("Реєстрація пройшла успішно", new { userId = id });
        }

        // LOGIN — авторизація, повертає токен сесії та дані профілю
        private Response Login(Request req)
        {
            var d = req.DataAs<LoginData>();
            if (d == null || string.IsNullOrWhiteSpace(d.Login) || string.IsNullOrEmpty(d.Password))
                return Response.Error("Введіть логін і пароль");

            var user = _db.CheckUser(d.Login, d.Password);
            if (user == null) return Response.Error("Невірний логін або пароль");

            var token = Guid.NewGuid().ToString("N");
            Sessions[token] = user;
            return Response.Ok("Вітаємо, " + user.FirstName + "!", new { token, user });
        }

        // LOGOUT — завершення сесії
        private Response Logout(Request req)
        {
            if (req.Token != null) Sessions.TryRemove(req.Token, out _);
            return Response.Ok("Сесію завершено");
        }

        // GET_SEATS — пошук автокрісел за фільтрами
        private Response GetSeats(Request req)
        {
            var f = req.DataAs<SearchData>() ?? new SearchData();
            if (f.MinPrice < 0 || f.MaxPrice < f.MinPrice)
                return Response.Error("Некоректний діапазон цін");
            var list = _db.SearchSeats(f);
            return list.Count == 0
                ? Response.Ok("За заданими критеріями нічого не знайдено", list)
                : Response.Ok("Знайдено товарів: " + list.Count, list);
        }

        // GET_SEAT — картка одного товару
        private Response GetSeat(Request req)
        {
            var d = req.DataAs<IdData>();
            if (d == null) return Response.Error("Не вказано Id товару");
            var seat = _db.GetSeat(d.Id);
            return seat == null ? Response.Error("Товар не знайдено") : Response.Ok("OK", seat);
        }

        // CREATE_ORDER — оформлення замовлення (тільки для авторизованих)
        private Response CreateOrder(Request req)
        {
            var user = CurrentUser(req);
            if (user == null) return Response.Error("Потрібна авторизація");

            var d = req.DataAs<OrderData>();
            if (d == null || d.Items.Count == 0) return Response.Error("Кошик порожній");
            if (string.IsNullOrWhiteSpace(d.Address) || string.IsNullOrWhiteSpace(d.Phone) ||
                string.IsNullOrWhiteSpace(d.Delivery) || string.IsNullOrWhiteSpace(d.Payment))
                return Response.Error("Заповніть адресу, телефон, спосіб доставки й оплати");
            if (d.Items.Any(i => i.Quantity < 1))
                return Response.Error("Некоректна кількість товару");

            // однакові товари об'єднуємо в одну позицію
            d.Items = d.Items.GroupBy(i => i.SeatId)
                             .Select(g => new OrderItemData { SeatId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                             .ToList();

            var (orderId, total, error) = _db.CreateOrder(user.Id, d);
            if (error != null) return Response.Error(error);
            return Response.Ok("Замовлення №" + orderId + " оформлено", new { orderId, total });
        }

        // GET_ORDERS — історія замовлень поточного користувача
        private Response GetOrders(Request req)
        {
            var user = CurrentUser(req);
            if (user == null) return Response.Error("Потрібна авторизація");
            var orders = _db.GetOrders(user.Id);
            return Response.Ok("Замовлень: " + orders.Count, orders);
        }

        // CANCEL_ORDER — покупець скасовує власне замовлення, поки воно має статус «Нове»
        private Response CancelOrder(Request req)
        {
            var user = CurrentUser(req);
            if (user == null) return Response.Error("Потрібна авторизація");
            var d = req.DataAs<IdData>();
            var info = d == null ? null : _db.GetOrderInfo(d.Id);
            if (info == null || info.Value.userId != user.Id) return Response.Error("Замовлення не знайдено");
            if (info.Value.status != OrderStatuses.New)
                return Response.Error("Скасувати можна лише нове замовлення (поточний статус: " + info.Value.status + ")");
            _db.SetOrderStatus(d!.Id, OrderStatuses.Cancelled);
            return Response.Ok("Замовлення №" + d.Id + " скасовано");
        }

        // GET_ALL_ORDERS — усі замовлення магазину (тільки адміністратор)
        private Response GetAllOrders(Request req)
        {
            var user = CurrentUser(req);
            if (user == null || user.Role != "admin") return Response.Error("Доступ заборонено");
            var orders = _db.GetOrders(null);
            return Response.Ok("Замовлень: " + orders.Count, orders);
        }

        // SET_ORDER_STATUS — зміна статусу замовлення (тільки адміністратор)
        private Response SetOrderStatus(Request req)
        {
            var user = CurrentUser(req);
            if (user == null || user.Role != "admin") return Response.Error("Доступ заборонено");
            var d = req.DataAs<StatusData>();
            if (d == null || !OrderStatuses.All.Contains(d.Status)) return Response.Error("Некоректний статус");
            var info = _db.GetOrderInfo(d.OrderId);
            if (info == null) return Response.Error("Замовлення не знайдено");
            if (info.Value.status == OrderStatuses.Cancelled)
                return Response.Error("Скасоване замовлення змінити не можна");
            _db.SetOrderStatus(d.OrderId, d.Status);
            return Response.Ok("Статус замовлення №" + d.OrderId + ": " + d.Status);
        }

        // SAVE_SEAT — додавання або зміна товару (тільки адміністратор)
        private Response SaveSeat(Request req)
        {
            var user = CurrentUser(req);
            if (user == null || user.Role != "admin") return Response.Error("Доступ заборонено");

            var s = req.DataAs<CarSeatDto>();
            if (s == null || string.IsNullOrWhiteSpace(s.Name) || string.IsNullOrWhiteSpace(s.Brand) ||
                string.IsNullOrWhiteSpace(s.Group) || s.Price <= 0 || s.Stock < 0)
                return Response.Error("Некоректні дані товару");

            var id = _db.SaveSeat(s);
            if (id == 0) return Response.Error("Товар не знайдено");
            return Response.Ok(s.Id == 0 ? "Товар додано" : "Товар змінено", new { id });
        }

        // DELETE_SEAT — логічне видалення товару (тільки адміністратор)
        private Response DeleteSeat(Request req)
        {
            var user = CurrentUser(req);
            if (user == null || user.Role != "admin") return Response.Error("Доступ заборонено");
            var d = req.DataAs<IdData>();
            if (d == null || !_db.DeactivateSeat(d.Id)) return Response.Error("Товар не знайдено");
            return Response.Ok("Товар вилучено з каталогу");
        }
    }
}
