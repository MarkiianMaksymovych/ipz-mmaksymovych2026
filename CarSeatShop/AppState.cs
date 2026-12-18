using System.Collections.ObjectModel;

namespace CarSeatShop
{
    /// <summary>Стан застосунку: поточний користувач і кошик. Каталог тепер зберігається на сервері.</summary>
    public static class AppState
    {
        public static User? CurrentUser { get; set; }
        public static ObservableCollection<CartItem> Cart = new ObservableCollection<CartItem>();

        public static bool IsAdmin => CurrentUser != null && CurrentUser.Role == "admin";

        public static readonly string[] Groups =
            { "0+ (до 13 кг)", "0+/1 (0–18 кг)", "1 (9–18 кг)", "1/2/3 (9–36 кг)", "2/3 (15–36 кг)" };

        public static readonly string[] OrderStatuses =
            { "Нове", "Підтверджене", "Відправлене", "Виконане", "Скасоване" };
    }
}
