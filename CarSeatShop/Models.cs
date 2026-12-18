using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows;

namespace CarSeatShop
{
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }
    }

    public class User
    {
        public int Id { get; set; }
        public string Role { get; set; } = "customer";
        public string Login { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string? Email { get; set; }
        public string? Phone { get; set; }
    }

    public class CarSeat : ObservableObject
    {
        private int _stock;
        private string _name = "";
        private string _brand = "";
        private string _group = "";
        private bool _isofix;
        private decimal _price;
        private string _description = "";

        public int Id { get; set; }
        public string Name { get { return _name; } set { _name = value; OnPropertyChanged(); } }
        public string Brand { get { return _brand; } set { _brand = value; OnPropertyChanged(); } }
        public string Group { get { return _group; } set { _group = value; OnPropertyChanged(); } }
        public bool Isofix { get { return _isofix; } set { _isofix = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsofixText)); } }
        public decimal Price { get { return _price; } set { _price = value; OnPropertyChanged(); } }
        public string Description { get { return _description; } set { _description = value; OnPropertyChanged(); } }
        public int Stock
        {
            get { return _stock; }
            set { _stock = value; OnPropertyChanged(); OnPropertyChanged(nameof(StockText)); }
        }

        [JsonIgnore] public string IsofixText { get { return Isofix ? "Так" : "Ні"; } }
        [JsonIgnore] public string StockText { get { return Stock > 0 ? Stock + " шт." : "немає"; } }

        public CarSeat Clone() => new CarSeat
        {
            Id = Id, Name = Name, Brand = Brand, Group = Group, Isofix = Isofix,
            Price = Price, Stock = Stock, Description = Description
        };
    }

    public class CartItem : ObservableObject
    {
        private int _quantity;
        public CarSeat Seat { get; set; } = new CarSeat();
        public int Quantity
        {
            get { return _quantity; }
            set { _quantity = value; OnPropertyChanged(); OnPropertyChanged("Total"); }
        }
        public decimal Total { get { return Seat.Price * Quantity; } }
    }

    public class OrderLine
    {
        public int SeatId { get; set; }
        public string SeatName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal Sum => Price * Quantity;
    }

    public class Order : ObservableObject
    {
        private string _status = "";
        public int Id { get; set; }
        public string CreatedAt { get; set; } = "";
        public string Status { get { return _status; } set { _status = value; OnPropertyChanged(); } }
        public string Delivery { get; set; } = "";
        public string Payment { get; set; } = "";
        public string Address { get; set; } = "";
        public string Phone { get; set; } = "";
        public string CustomerLogin { get; set; } = "";
        public string CustomerName { get; set; } = "";
        public decimal Total { get; set; }
        public List<OrderLine> Items { get; set; } = new List<OrderLine>();
    }

    // Модель фільтра й каталогу: до неї прив'язується вікно каталогу
    public class CatalogViewModel : ObservableObject
    {
        private CarSeat? _selected;
        private string _group = "Усі";
        private string _brand = "Усі";
        private bool _onlyIsofix;
        private decimal _minPrice = 0;
        private decimal _maxPrice = 50000;
        private string _status = "";

        public ObservableCollection<CarSeat> Seats { get; } = new ObservableCollection<CarSeat>();
        public string[] Groups { get; set; }
        public ObservableCollection<string> Brands { get; } = new ObservableCollection<string> { "Усі" };

        public string SelectedGroup { get { return _group; } set { _group = value; OnPropertyChanged(); } }
        public string SelectedBrand { get { return _brand; } set { _brand = value; OnPropertyChanged(); } }
        public bool OnlyIsofix { get { return _onlyIsofix; } set { _onlyIsofix = value; OnPropertyChanged(); } }
        public decimal MinPrice { get { return _minPrice; } set { _minPrice = value; OnPropertyChanged(); } }
        public decimal MaxPrice { get { return _maxPrice; } set { _maxPrice = value; OnPropertyChanged(); } }
        public CarSeat? SelectedSeat { get { return _selected; } set { _selected = value; OnPropertyChanged(); } }
        public string StatusText { get { return _status; } set { _status = value; OnPropertyChanged(); } }

        public CatalogViewModel()
        {
            Groups = new[] { "Усі" }.Concat(AppState.Groups).ToArray();
        }

        /// <summary>Скидає фільтри і завантажує весь каталог (заодно оновлює список брендів).</summary>
        public async Task<bool> LoadAll(Window owner)
        {
            var resp = await Api.Call(owner, "GET_SEATS", new { });
            if (resp == null || !resp.IsOk) return false;
            var all = resp.DataAs<List<CarSeat>>() ?? new List<CarSeat>();

            var keep = SelectedBrand;
            Brands.Clear();
            Brands.Add("Усі");
            foreach (var b in all.Select(s => s.Brand).Distinct().OrderBy(b => b)) Brands.Add(b);
            SelectedBrand = Brands.Contains(keep) ? keep : "Усі";

            return await Search(owner);
        }

        /// <summary>Пошук на сервері за поточними фільтрами (команда GET_SEATS).</summary>
        public async Task<bool> Search(Window owner)
        {
            var selectedId = SelectedSeat?.Id;
            var resp = await Api.Call(owner, "GET_SEATS", new
            {
                group = SelectedGroup,
                brand = SelectedBrand,
                onlyIsofix = OnlyIsofix,
                minPrice = MinPrice,
                maxPrice = MaxPrice
            });
            if (resp == null || !resp.IsOk) return false;

            Seats.Clear();
            foreach (var s in resp.DataAs<List<CarSeat>>() ?? new List<CarSeat>()) Seats.Add(s);
            SelectedSeat = Seats.FirstOrDefault(s => s.Id == selectedId);
            StatusText = resp.Message;
            return true;
        }
    }

    public class CartViewModel : ObservableObject
    {
        private decimal _total;
        public ObservableCollection<CartItem> Items { get { return AppState.Cart; } }
        public string[] DeliveryMethods { get; set; }
        public string[] PaymentMethods { get; set; }
        public string? Delivery { get; set; }
        public string? Payment { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public decimal TotalSum { get { return _total; } set { _total = value; OnPropertyChanged(); } }

        public CartViewModel()
        {
            DeliveryMethods = new[] { "Нова пошта", "Укрпошта", "Самовивіз" };
            PaymentMethods = new[] { "Карткою онлайн", "Накладений платіж" };
            Phone = AppState.CurrentUser?.Phone;
            Recalc();
        }
        public void Recalc() { TotalSum = Items.Sum(i => i.Total); }
    }
}
