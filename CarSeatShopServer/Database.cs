using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace CarSeatShopServer
{
    /// <summary>
    /// Робота з базою даних SQLite. Кожен виклик відкриває власне з'єднання,
    /// тому методи можна безпечно викликати з потоків різних клієнтів.
    /// </summary>
    public class Database
    {
        private readonly string _connectionString;

        public Database(string fileName)
        {
            _connectionString = "Data Source=" + fileName;
        }

        public string FileName => _connectionString.Substring("Data Source=".Length);

        private SqliteConnection Open()
        {
            var c = new SqliteConnection(_connectionString);
            c.Open();
            return c;
        }

        private static SqliteCommand Cmd(SqliteConnection c, string sql, SqliteTransaction? tx = null)
        {
            var cmd = c.CreateCommand();
            cmd.CommandText = sql;
            if (tx != null) cmd.Transaction = tx;
            return cmd;
        }

        private static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

        // ===================== Створення структури БД =====================

        public void Initialize()
        {
            using var c = Open();
            Cmd(c, @"
                CREATE TABLE IF NOT EXISTS Users (
                    Id           INTEGER PRIMARY KEY AUTOINCREMENT,
                    Login        TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    Salt         TEXT NOT NULL,
                    FirstName    TEXT NOT NULL,
                    LastName     TEXT NOT NULL,
                    Email        TEXT,
                    Phone        TEXT,
                    Role         TEXT NOT NULL DEFAULT 'customer',
                    CreatedAt    TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS CarSeats (
                    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name        TEXT NOT NULL,
                    Brand       TEXT NOT NULL,
                    SeatGroup   TEXT NOT NULL,
                    Isofix      INTEGER NOT NULL,
                    Price       REAL NOT NULL,
                    Stock       INTEGER NOT NULL,
                    Description TEXT,
                    IsActive    INTEGER NOT NULL DEFAULT 1
                );
                CREATE TABLE IF NOT EXISTS Orders (
                    Id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId    INTEGER NOT NULL REFERENCES Users(Id),
                    CreatedAt TEXT NOT NULL,
                    Delivery  TEXT NOT NULL,
                    Payment   TEXT NOT NULL,
                    Address   TEXT NOT NULL,
                    Phone     TEXT NOT NULL,
                    Total     REAL NOT NULL,
                    Status    TEXT NOT NULL DEFAULT 'Нове'
                );
                CREATE TABLE IF NOT EXISTS OrderItems (
                    Id       INTEGER PRIMARY KEY AUTOINCREMENT,
                    OrderId  INTEGER NOT NULL REFERENCES Orders(Id),
                    SeatId   INTEGER NOT NULL REFERENCES CarSeats(Id),
                    Quantity INTEGER NOT NULL,
                    Price    REAL NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Logs (
                    Id      INTEGER PRIMARY KEY AUTOINCREMENT,
                    Time    TEXT NOT NULL,
                    Level   TEXT NOT NULL,
                    Client  TEXT,
                    Command TEXT,
                    Message TEXT
                );").ExecuteNonQuery();

            // Початкове наповнення демонстраційними даними, якщо база щойно створена
            var count = Convert.ToInt32(Cmd(c, "SELECT COUNT(*) FROM CarSeats").ExecuteScalar());
            if (count == 0)
            {
                Seed(c);
                c.Close();
                SeedOrders();
            }
        }

        private void Seed(SqliteConnection c)
        {
            var seats = new[]
            {
                new CarSeatDto{Name="Pebble 360",Brand="Maxi-Cosi",Group="0+ (до 13 кг)",Isofix=true,Price=8500,Stock=5,Description="Автокрісло-переноска для немовлят, обертання 360°."},
                new CarSeatDto{Name="Cloud T i-Size",Brand="Cybex",Group="0+ (до 13 кг)",Isofix=true,Price=11800,Stock=4,Description="Переноска з функцією «лежачи» поза автомобілем."},
                new CarSeatDto{Name="Primo Viaggio SL",Brand="Peg Perego",Group="0+ (до 13 кг)",Isofix=false,Price=5600,Stock=7,Description="Легка переноска, кріплення штатним ременем."},
                new CarSeatDto{Name="Sirona S",Brand="Cybex",Group="0+/1 (0–18 кг)",Isofix=true,Price=14500,Stock=3,Description="Поворотне крісло, тест на бічні удари."},
                new CarSeatDto{Name="Dualfix",Brand="Britax Römer",Group="0+/1 (0–18 кг)",Isofix=true,Price=13200,Stock=4,Description="Поворотне автокрісло з 3 режимами нахилу."},
                new CarSeatDto{Name="i-Spin 360",Brand="Joie",Group="0+/1 (0–18 кг)",Isofix=true,Price=11900,Stock=2,Description="Поворотне крісло стандарту i-Size."},
                new CarSeatDto{Name="Duo Plus",Brand="Britax Römer",Group="1 (9–18 кг)",Isofix=true,Price=9400,Stock=5,Description="Крісло з п'ятиточковими ременями та якорем Top Tether."},
                new CarSeatDto{Name="Pearl Pro 2",Brand="Maxi-Cosi",Group="1 (9–18 кг)",Isofix=true,Price=8900,Stock=0,Description="Модульне крісло, встановлюється на базу FamilyFix."},
                new CarSeatDto{Name="Beone SP",Brand="Nania",Group="1/2/3 (9–36 кг)",Isofix=false,Price=2800,Stock=8,Description="Бюджетне крісло «на виріст»."},
                new CarSeatDto{Name="Transcend",Brand="Joie",Group="1/2/3 (9–36 кг)",Isofix=true,Price=7300,Stock=6,Description="Трансформується з крісла з ременями в бустер зі спинкою."},
                new CarSeatDto{Name="Oasys 2-3",Brand="Chicco",Group="2/3 (15–36 кг)",Isofix=false,Price=3200,Stock=10,Description="Крісло для дітей від 3 до 12 років."},
                new CarSeatDto{Name="Solution T",Brand="Cybex",Group="2/3 (15–36 кг)",Isofix=true,Price=6900,Stock=6,Description="Підвищена безпека, регульований підголовник."},
                new CarSeatDto{Name="Kidfix i-Size",Brand="Britax Römer",Group="2/3 (15–36 кг)",Isofix=true,Price=7800,Stock=5,Description="Система SecureGuard зменшує тиск ременя на живіт."},
                new CarSeatDto{Name="RodiFix Pro",Brand="Maxi-Cosi",Group="2/3 (15–36 кг)",Isofix=true,Price=6400,Stock=9,Description="Регулювання ширини й висоти разом з дитиною."}
            };
            foreach (var s in seats) InsertSeat(c, s);

            // Обліковий запис адміністратора та демонстраційні покупці
            InsertUser(c, new RegisterData { Login = "admin", Password = "admin123", FirstName = "Адміністратор",
                LastName = "Магазину", Email = "admin@carseatshop.ua" }, "admin");
            InsertUser(c, new RegisterData { Login = "ivan", Password = "ivan1234", FirstName = "Іван",
                LastName = "Петренко", Email = "ivan.petrenko@gmail.com", Phone = "+380501112233" }, "customer");
            InsertUser(c, new RegisterData { Login = "olena", Password = "olena1234", FirstName = "Олена",
                LastName = "Коваль", Email = "olena.koval@ukr.net", Phone = "+380671234567" }, "customer");
        }

        // Демонстраційні замовлення створюються тим самим методом, що й реальні
        private void SeedOrders()
        {
            CreateOrder(2, new OrderData
            {
                Items = { new OrderItemData { SeatId = 1, Quantity = 1 }, new OrderItemData { SeatId = 11, Quantity = 1 } },
                Delivery = "Нова пошта", Payment = "Карткою онлайн",
                Address = "м. Київ, відділення №5", Phone = "+380501112233"
            });
            CreateOrder(3, new OrderData
            {
                Items = { new OrderItemData { SeatId = 12, Quantity = 2 } },
                Delivery = "Самовивіз", Payment = "Накладений платіж",
                Address = "м. Львів, вул. Степана Бандери, 12", Phone = "+380671234567"
            });
            SetOrderStatus(1, "Відправлене");
        }

        // ===================== Користувачі =====================

        private static string Hash(string password, byte[] salt)
        {
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10000, HashAlgorithmName.SHA256, 32);
            return Convert.ToBase64String(hash);
        }

        private static int InsertUser(SqliteConnection c, RegisterData d, string role)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var cmd = Cmd(c, @"INSERT INTO Users (Login, PasswordHash, Salt, FirstName, LastName, Email, Phone, Role, CreatedAt)
                               VALUES (@login, @hash, @salt, @fn, @ln, @email, @phone, @role, @at);
                               SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("@login", d.Login.Trim());
            cmd.Parameters.AddWithValue("@hash", Hash(d.Password, salt));
            cmd.Parameters.AddWithValue("@salt", Convert.ToBase64String(salt));
            cmd.Parameters.AddWithValue("@fn", d.FirstName.Trim());
            cmd.Parameters.AddWithValue("@ln", d.LastName.Trim());
            cmd.Parameters.AddWithValue("@email", (object?)d.Email ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@phone", (object?)d.Phone ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@role", role);
            cmd.Parameters.AddWithValue("@at", Now());
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public bool LoginExists(string login)
        {
            using var c = Open();
            var cmd = Cmd(c, "SELECT COUNT(*) FROM Users WHERE Login = @login");
            cmd.Parameters.AddWithValue("@login", login.Trim());
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public int RegisterUser(RegisterData d)
        {
            using var c = Open();
            return InsertUser(c, d, "customer");
        }

        /// <summary>Повертає користувача, якщо логін і пароль правильні, інакше null.</summary>
        public UserDto? CheckUser(string login, string password)
        {
            using var c = Open();
            var cmd = Cmd(c, @"SELECT Id, Login, PasswordHash, Salt, FirstName, LastName, Email, Phone, Role
                               FROM Users WHERE Login = @login");
            cmd.Parameters.AddWithValue("@login", login.Trim());
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            var salt = Convert.FromBase64String(r.GetString(3));
            if (Hash(password, salt) != r.GetString(2)) return null;

            return new UserDto
            {
                Id = (int)r.GetInt64(0),
                Login = r.GetString(1),
                FirstName = r.GetString(4),
                LastName = r.GetString(5),
                Email = r.IsDBNull(6) ? null : r.GetString(6),
                Phone = r.IsDBNull(7) ? null : r.GetString(7),
                Role = r.GetString(8)
            };
        }

        // ===================== Автокрісла =====================

        private static CarSeatDto ReadSeat(SqliteDataReader r) => new CarSeatDto
        {
            Id = (int)r.GetInt64(0),
            Name = r.GetString(1),
            Brand = r.GetString(2),
            Group = r.GetString(3),
            Isofix = r.GetInt64(4) != 0,
            Price = (decimal)r.GetDouble(5),
            Stock = (int)r.GetInt64(6),
            Description = r.IsDBNull(7) ? "" : r.GetString(7)
        };

        private const string SeatColumns = "Id, Name, Brand, SeatGroup, Isofix, Price, Stock, Description";

        public List<CarSeatDto> SearchSeats(SearchData f)
        {
            using var c = Open();
            var sql = "SELECT " + SeatColumns + " FROM CarSeats WHERE IsActive = 1 AND Price BETWEEN @min AND @max";
            var cmd = Cmd(c, "");
            cmd.Parameters.AddWithValue("@min", (double)f.MinPrice);
            cmd.Parameters.AddWithValue("@max", (double)f.MaxPrice);
            if (!string.IsNullOrEmpty(f.Group) && f.Group != "Усі")
            {
                sql += " AND SeatGroup = @group";
                cmd.Parameters.AddWithValue("@group", f.Group);
            }
            if (!string.IsNullOrEmpty(f.Brand) && f.Brand != "Усі")
            {
                sql += " AND Brand = @brand";
                cmd.Parameters.AddWithValue("@brand", f.Brand);
            }
            if (f.OnlyIsofix) sql += " AND Isofix = 1";
            cmd.CommandText = sql + " ORDER BY Price";

            var list = new List<CarSeatDto>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(ReadSeat(r));
            return list;
        }

        public CarSeatDto? GetSeat(int id)
        {
            using var c = Open();
            var cmd = Cmd(c, "SELECT " + SeatColumns + " FROM CarSeats WHERE Id = @id AND IsActive = 1");
            cmd.Parameters.AddWithValue("@id", id);
            using var r = cmd.ExecuteReader();
            return r.Read() ? ReadSeat(r) : null;
        }

        private static int InsertSeat(SqliteConnection c, CarSeatDto s)
        {
            var cmd = Cmd(c, @"INSERT INTO CarSeats (Name, Brand, SeatGroup, Isofix, Price, Stock, Description)
                               VALUES (@n, @b, @g, @i, @p, @s, @d); SELECT last_insert_rowid();");
            FillSeat(cmd, s);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private static void FillSeat(SqliteCommand cmd, CarSeatDto s)
        {
            cmd.Parameters.AddWithValue("@n", s.Name.Trim());
            cmd.Parameters.AddWithValue("@b", s.Brand.Trim());
            cmd.Parameters.AddWithValue("@g", s.Group.Trim());
            cmd.Parameters.AddWithValue("@i", s.Isofix ? 1 : 0);
            cmd.Parameters.AddWithValue("@p", (double)s.Price);
            cmd.Parameters.AddWithValue("@s", s.Stock);
            cmd.Parameters.AddWithValue("@d", s.Description ?? "");
        }

        /// <summary>Додає (Id = 0) або змінює автокрісло. Повертає його Id або 0, якщо товар не знайдено.</summary>
        public int SaveSeat(CarSeatDto s)
        {
            using var c = Open();
            if (s.Id == 0) return InsertSeat(c, s);

            var cmd = Cmd(c, @"UPDATE CarSeats SET Name=@n, Brand=@b, SeatGroup=@g, Isofix=@i, Price=@p,
                               Stock=@s, Description=@d WHERE Id=@id AND IsActive = 1");
            FillSeat(cmd, s);
            cmd.Parameters.AddWithValue("@id", s.Id);
            return cmd.ExecuteNonQuery() == 1 ? s.Id : 0;
        }

        /// <summary>Логічне видалення: товар стає неактивним, історія замовлень зберігається.</summary>
        public bool DeactivateSeat(int id)
        {
            using var c = Open();
            var cmd = Cmd(c, "UPDATE CarSeats SET IsActive = 0 WHERE Id = @id AND IsActive = 1");
            cmd.Parameters.AddWithValue("@id", id);
            return cmd.ExecuteNonQuery() == 1;
        }

        // ===================== Замовлення =====================

        /// <summary>
        /// Створює замовлення в одній транзакції: перевіряє і зменшує залишки,
        /// записує замовлення та його позиції. Якщо хоч одного товару бракує —
        /// транзакція відкочується і повертається текст помилки.
        /// </summary>
        public (int orderId, decimal total, string? error) CreateOrder(int userId, OrderData d)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();
            try
            {
                decimal total = 0;
                var lines = new List<(int seatId, int qty, decimal price)>();

                foreach (var item in d.Items)
                {
                    var get = Cmd(c, "SELECT Name, Price, Stock FROM CarSeats WHERE Id=@id AND IsActive=1", tx);
                    get.Parameters.AddWithValue("@id", item.SeatId);
                    string name; decimal price; int stock;
                    using (var r = get.ExecuteReader())
                    {
                        if (!r.Read()) { tx.Rollback(); return (0, 0, "Товар з Id=" + item.SeatId + " не знайдено"); }
                        name = r.GetString(0); price = (decimal)r.GetDouble(1); stock = (int)r.GetInt64(2);
                    }
                    if (stock < item.Quantity)
                    {
                        tx.Rollback();
                        return (0, 0, $"Недостатньо товару «{name}»: на складі {stock} шт.");
                    }

                    var upd = Cmd(c, "UPDATE CarSeats SET Stock = Stock - @q WHERE Id = @id AND Stock >= @q", tx);
                    upd.Parameters.AddWithValue("@q", item.Quantity);
                    upd.Parameters.AddWithValue("@id", item.SeatId);
                    upd.ExecuteNonQuery();

                    lines.Add((item.SeatId, item.Quantity, price));
                    total += price * item.Quantity;
                }

                var ins = Cmd(c, @"INSERT INTO Orders (UserId, CreatedAt, Delivery, Payment, Address, Phone, Total)
                                   VALUES (@u, @at, @del, @pay, @addr, @ph, @t); SELECT last_insert_rowid();", tx);
                ins.Parameters.AddWithValue("@u", userId);
                ins.Parameters.AddWithValue("@at", Now());
                ins.Parameters.AddWithValue("@del", d.Delivery);
                ins.Parameters.AddWithValue("@pay", d.Payment);
                ins.Parameters.AddWithValue("@addr", d.Address);
                ins.Parameters.AddWithValue("@ph", d.Phone);
                ins.Parameters.AddWithValue("@t", (double)total);
                var orderId = Convert.ToInt32(ins.ExecuteScalar());

                foreach (var l in lines)
                {
                    var li = Cmd(c, "INSERT INTO OrderItems (OrderId, SeatId, Quantity, Price) VALUES (@o, @s, @q, @p)", tx);
                    li.Parameters.AddWithValue("@o", orderId);
                    li.Parameters.AddWithValue("@s", l.seatId);
                    li.Parameters.AddWithValue("@q", l.qty);
                    li.Parameters.AddWithValue("@p", (double)l.price);
                    li.ExecuteNonQuery();
                }

                tx.Commit();
                return (orderId, total, null);
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        /// <summary>Замовлення одного користувача або всі (userId = null, для адміністратора).</summary>
        public List<OrderDto> GetOrders(int? userId)
        {
            using var c = Open();
            var orders = new List<OrderDto>();
            var cmd = Cmd(c, @"SELECT o.Id, o.CreatedAt, o.Status, o.Delivery, o.Payment, o.Address, o.Total,
                                      o.Phone, u.Login, u.FirstName || ' ' || u.LastName
                               FROM Orders o JOIN Users u ON u.Id = o.UserId" +
                             (userId == null ? "" : " WHERE o.UserId = @u") + " ORDER BY o.Id DESC");
            if (userId != null) cmd.Parameters.AddWithValue("@u", userId.Value);
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                    orders.Add(new OrderDto
                    {
                        Id = (int)r.GetInt64(0), CreatedAt = r.GetString(1), Status = r.GetString(2),
                        Delivery = r.GetString(3), Payment = r.GetString(4), Address = r.GetString(5),
                        Total = (decimal)r.GetDouble(6), Phone = r.GetString(7),
                        CustomerLogin = r.GetString(8), CustomerName = r.GetString(9)
                    });
            }

            foreach (var o in orders)
            {
                var it = Cmd(c, @"SELECT i.SeatId, s.Brand || ' ' || s.Name, i.Quantity, i.Price
                                  FROM OrderItems i JOIN CarSeats s ON s.Id = i.SeatId WHERE i.OrderId = @o");
                it.Parameters.AddWithValue("@o", o.Id);
                using var r = it.ExecuteReader();
                while (r.Read())
                    o.Items.Add(new OrderLineDto
                    {
                        SeatId = (int)r.GetInt64(0), SeatName = r.GetString(1),
                        Quantity = (int)r.GetInt64(2), Price = (decimal)r.GetDouble(3)
                    });
            }
            return orders;
        }

        /// <summary>Повертає (UserId, Status) замовлення або null, якщо його немає.</summary>
        public (int userId, string status)? GetOrderInfo(int orderId)
        {
            using var c = Open();
            var cmd = Cmd(c, "SELECT UserId, Status FROM Orders WHERE Id = @id");
            cmd.Parameters.AddWithValue("@id", orderId);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            return ((int)r.GetInt64(0), r.GetString(1));
        }

        /// <summary>
        /// Змінює статус замовлення. При скасуванні товари повертаються на склад
        /// (у тій самій транзакції).
        /// </summary>
        public void SetOrderStatus(int orderId, string status)
        {
            using var c = Open();
            using var tx = c.BeginTransaction();

            var get = Cmd(c, "SELECT Status FROM Orders WHERE Id = @id", tx);
            get.Parameters.AddWithValue("@id", orderId);
            var old = get.ExecuteScalar() as string;

            if (status == OrderStatuses.Cancelled && old != OrderStatuses.Cancelled)
            {
                var back = Cmd(c, @"UPDATE CarSeats SET Stock = Stock +
                                    (SELECT SUM(Quantity) FROM OrderItems WHERE OrderId = @o AND SeatId = CarSeats.Id)
                                    WHERE Id IN (SELECT SeatId FROM OrderItems WHERE OrderId = @o)", tx);
                back.Parameters.AddWithValue("@o", orderId);
                back.ExecuteNonQuery();
            }

            var upd = Cmd(c, "UPDATE Orders SET Status = @s WHERE Id = @id", tx);
            upd.Parameters.AddWithValue("@s", status);
            upd.Parameters.AddWithValue("@id", orderId);
            upd.ExecuteNonQuery();
            tx.Commit();
        }

        // ===================== Журнал =====================

        public void WriteLog(string level, string client, string command, string message)
        {
            try
            {
                using var c = Open();
                var cmd = Cmd(c, "INSERT INTO Logs (Time, Level, Client, Command, Message) VALUES (@t, @l, @c, @cmd, @m)");
                cmd.Parameters.AddWithValue("@t", Now());
                cmd.Parameters.AddWithValue("@l", level);
                cmd.Parameters.AddWithValue("@c", client);
                cmd.Parameters.AddWithValue("@cmd", command);
                cmd.Parameters.AddWithValue("@m", message);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // помилка журналу не повинна зупиняти обробку запиту
            }
        }
    }
}
