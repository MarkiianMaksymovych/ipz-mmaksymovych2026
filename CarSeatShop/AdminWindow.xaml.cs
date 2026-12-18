using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace CarSeatShop
{
    /// <summary>
    /// Вікно адміністратора: додавання, зміна та вилучення автокрісел
    /// (команди SAVE_SEAT і DELETE_SEAT), перехід до замовлень магазину.
    /// </summary>
    public partial class AdminWindow : Window
    {
        private CarSeat _editing = new CarSeat();

        public AdminWindow()
        {
            InitializeComponent();
            cbGroup.ItemsSource = AppState.Groups;
            SetEditing(new CarSeat { Group = AppState.Groups[0] });
        }

        // форма редагує копію, щоб скасовані зміни не потрапляли в таблицю
        private void SetEditing(CarSeat seat)
        {
            _editing = seat;
            formSeat.DataContext = _editing;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadSeats();

        private async System.Threading.Tasks.Task LoadSeats(int? selectId = null)
        {
            var resp = await Api.Call(this, "GET_SEATS", new { });
            if (resp == null || !resp.IsOk) return;
            var seats = (resp.DataAs<List<CarSeat>>() ?? new List<CarSeat>()).OrderBy(s => s.Id).ToList();
            gridSeats.ItemsSource = seats;
            if (selectId != null) gridSeats.SelectedItem = seats.FirstOrDefault(s => s.Id == selectId);
        }

        private void Seats_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (gridSeats.SelectedItem is CarSeat s) SetEditing(s.Clone());
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            gridSeats.SelectedItem = null;
            SetEditing(new CarSeat { Group = AppState.Groups[0] });
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var s = _editing;
                if (string.IsNullOrWhiteSpace(s.Name) || string.IsNullOrWhiteSpace(s.Brand) ||
                    string.IsNullOrWhiteSpace(s.Group))
                {
                    MessageBox.Show(this, "Заповніть модель, бренд і групу", "Помилка");
                    return;
                }
                if (s.Price <= 0 || s.Stock < 0)
                {
                    MessageBox.Show(this, "Ціна має бути більшою за 0, залишок — не від'ємним", "Помилка");
                    return;
                }

                var resp = await Api.Call(this, "SAVE_SEAT", new
                {
                    id = s.Id, name = s.Name, brand = s.Brand, group = s.Group, isofix = s.Isofix,
                    price = s.Price, stock = s.Stock, description = s.Description
                });
                if (resp == null || !resp.IsOk) return;

                var id = resp.Data.GetProperty("id").GetInt32();
                MessageBox.Show(this, resp.Message, "Готово");
                await LoadSeats(id);
            }
            catch (Exception ex) { MessageBox.Show(this, "Помилка: " + ex.Message); }
        }

        private async void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (gridSeats.SelectedItem is not CarSeat s)
            {
                MessageBox.Show(this, "Оберіть товар у таблиці", "Вилучення");
                return;
            }
            if (MessageBox.Show(this, $"Вилучити «{s.Brand} {s.Name}» з каталогу?", "Підтвердження",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            var resp = await Api.Call(this, "DELETE_SEAT", new { id = s.Id });
            if (resp != null && resp.IsOk)
            {
                New_Click(sender, e);
                await LoadSeats();
            }
        }

        private void Orders_Click(object sender, RoutedEventArgs e)
        {
            new OrdersWindow(true) { Owner = this }.ShowDialog();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
