using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CarSeatShop
{
    /// <summary>Відповідь сервера.</summary>
    public class ServerResponse
    {
        public string Status { get; set; } = "";
        public string Message { get; set; } = "";
        public JsonElement Data { get; set; }

        [JsonIgnore]
        public bool IsOk => Status == "OK";

        /// <summary>Перетворює поле data у потрібний клас.</summary>
        public T? DataAs<T>() =>
            Data.ValueKind == JsonValueKind.Undefined || Data.ValueKind == JsonValueKind.Null
                ? default
                : Data.Deserialize<T>(ServerConnection.Json);
    }

    /// <summary>
    /// Клієнт для обміну пакетами з сервером по TCP.
    /// Кожен запит: підключення -> пакет (рядок JSON) -> відповідь -> закриття з'єднання.
    /// Якщо сервер не відповідає протягом 3 секунд — генерується виняток TimeoutException.
    /// </summary>
    public static class ServerConnection
    {
        public static string Host { get; set; } = "127.0.0.1";
        public static int Port { get; set; } = 8888;
        public static int TimeoutMs { get; set; } = 3000;

        /// <summary>Токен сесії, отриманий після успішного входу.</summary>
        public static string? Token { get; set; }

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static async Task<ServerResponse> SendAsync(string command, object? data = null)
        {
            var packet = JsonSerializer.Serialize(new { command, token = Token, data }, Json);

            using var client = new TcpClient();
            var connect = client.ConnectAsync(Host, Port);
            if (await Task.WhenAny(connect, Task.Delay(TimeoutMs)) != connect)
                throw new TimeoutException("Сервер не відповідає (немає з'єднання протягом 3 с)");
            await connect; // прокидаємо можливу SocketException

            var stream = client.GetStream();
            var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            var reader = new StreamReader(stream, new UTF8Encoding(false));

            await writer.WriteLineAsync(packet);

            var read = reader.ReadLineAsync();
            if (await Task.WhenAny(read, Task.Delay(TimeoutMs)) != read)
                throw new TimeoutException("Сервер не надіслав відповідь протягом 3 с");

            var line = await read;
            if (line == null) throw new IOException("Сервер закрив з'єднання");

            return JsonSerializer.Deserialize<ServerResponse>(line, Json)
                   ?? throw new IOException("Порожня відповідь сервера");
        }
    }
}
