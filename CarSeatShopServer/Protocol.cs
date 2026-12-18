using System.Text.Json;
using System.Text.Json.Serialization;

namespace CarSeatShopServer
{
    /// <summary>
    /// Формат пакета даних між клієнтом і сервером.
    /// Один пакет = один рядок JSON у кодуванні UTF-8, що закінчується символом '\n'.
    /// Запит:  {"command":"LOGIN","token":null,"data":{"login":"...","password":"..."}}
    /// Відповідь: {"status":"OK","message":"...","data":{...}}
    /// </summary>
    public class Request
    {
        public string Command { get; set; } = "";
        public string? Token { get; set; }
        public JsonElement Data { get; set; }

        /// <summary>Повертає рядкове поле з data або null.</summary>
        public string? GetString(string name)
        {
            if (Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(name, out var v) &&
                v.ValueKind == JsonValueKind.String)
                return v.GetString();
            return null;
        }

        /// <summary>Десеріалізує поле data у потрібний клас.</summary>
        public T? DataAs<T>()
        {
            if (Data.ValueKind != JsonValueKind.Object) return default;
            return Data.Deserialize<T>(Protocol.Json);
        }
    }

    public class Response
    {
        public string Status { get; set; } = "OK";
        public string Message { get; set; } = "";
        public object? Data { get; set; }

        public static Response Ok(string message, object? data = null)
            => new Response { Status = "OK", Message = message, Data = data };

        public static Response Error(string message)
            => new Response { Status = "ERROR", Message = message };
    }

    public static class Protocol
    {
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            // щоб кирилиця в пакетах була читабельною, а не А...
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
    }

    // ---------- Об'єкти, які передаються в полі data ----------

    public class RegisterData
    {
        public string Login { get; set; } = "";
        public string Password { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string? Email { get; set; }
        public string? Phone { get; set; }
    }

    public class LoginData
    {
        public string Login { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class SearchData
    {
        public string? Group { get; set; }
        public string? Brand { get; set; }
        public bool OnlyIsofix { get; set; }
        public decimal MinPrice { get; set; } = 0;
        public decimal MaxPrice { get; set; } = decimal.MaxValue;
    }

    public class IdData
    {
        public int Id { get; set; }
    }

    public class OrderItemData
    {
        public int SeatId { get; set; }
        public int Quantity { get; set; }
    }

    public class OrderData
    {
        public List<OrderItemData> Items { get; set; } = new();
        public string Delivery { get; set; } = "";
        public string Payment { get; set; } = "";
        public string Address { get; set; } = "";
        public string Phone { get; set; } = "";
    }

    public class UserDto
    {
        public int Id { get; set; }
        public string Login { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Role { get; set; } = "customer";
    }

    public class CarSeatDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Brand { get; set; } = "";
        public string Group { get; set; } = "";
        public bool Isofix { get; set; }
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public string Description { get; set; } = "";
    }

    public class OrderLineDto
    {
        public int SeatId { get; set; }
        public string SeatName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal Price { get; set; }
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public string CreatedAt { get; set; } = "";
        public string Status { get; set; } = "";
        public string Delivery { get; set; } = "";
        public string Payment { get; set; } = "";
        public string Address { get; set; } = "";
        public string Phone { get; set; } = "";
        public string CustomerLogin { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public decimal Total { get; set; }
        public List<OrderLineDto> Items { get; set; } = new();
    }

    public class StatusData
    {
        public int OrderId { get; set; }
        public string Status { get; set; } = "";
    }

    /// <summary>Допустимі статуси замовлення.</summary>
    public static class OrderStatuses
    {
        public const string New = "Нове";
        public const string Confirmed = "Підтверджене";
        public const string Shipped = "Відправлене";
        public const string Done = "Виконане";
        public const string Cancelled = "Скасоване";
        public static readonly string[] All = { New, Confirmed, Shipped, Done, Cancelled };
    }
}
