using System;
using System.Linq;
using System.Windows;

namespace CarSeatShop
{
    public partial class CatalogWindow : Window
    {
        private CatalogViewModel vm = new CatalogViewModel();

        public CatalogWindow()
        {
            InitializeComponent();
            DataContext = vm;
            var u = AppState.CurrentUser;
            tbUser.Text = (AppState.IsAdmin ? "Адміністратор: " : "Покупець: ") +
                          (u != null ? u.FirstName + " " + u.LastName + " (" + u.Login + ")" : "—");
            if (AppState.IsAdmin) btnAdmin.Visibility = Visibility.Visible;
        }

        // при відкритті вікна каталог завантажується з сервера
        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await vm.LoadAll(this);
        }

        private async void Search_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (vm.MinPrice < 0 || vm.MaxPrice < vm.MinPrice)
                {
                    MessageBox.Show(this, "Некоректний діапазон цін", "Пошук");
                    return;
                }
                if (await vm.Search(this) && vm.Seats.Count == 0)
                    MessageBox.Show(this, "За заданими критеріями нічого не знайдено", "Пошук");
            }
            catch (Exception ex) { MessageBox.Show(this, "Помилка пошуку: " + ex.Message); }
        }

        private async void Reset_Click(object sender, RoutedEventArgs e)
        {
            vm.SelectedGroup = "Усі";
            vm.SelectedBrand = "Усі";
            vm.OnlyIsofix = false;
            vm.MinPrice = 0;
            vm.MaxPrice = 50000;
            await vm.LoadAll(this);
        }

        private void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var seat = vm.SelectedSeat;
                if (seat == null) { MessageBox.Show(this, "Оберіть автокрісло зі списку"); return; }
                if (seat.Stock <= 0) { MessageBox.Show(this, "Цього товару немає в наявності", "Кошик"); return; }

                var item = AppState.Cart.FirstOrDefault(c => c.Seat.Id == seat.Id);
                if (item != null && item.Quantity >= seat.Stock)
                {
                    MessageBox.Show(this, $"На складі лише {seat.Stock} шт. «{seat.Name}»", "Кошик");
                    return;
                }
                if (item == null) AppState.Cart.Add(new CartItem { Seat = seat, Quantity = 1 });
                else item.Quantity++;
                MessageBox.Show(this, "Додано до кошика: " + seat.Brand + " " + seat.Name, "Кошик");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private async void Cart_Click(object sender, RoutedEventArgs e)
        {
            var w = new CartWindow { Owner = this };   // діалогове вікно
            if (w.ShowDialog() == true)
                await vm.Search(this);                 // після замовлення оновлюємо залишки
        }

        private void Orders_Click(object sender, RoutedEventArgs e)
        {
            new OrdersWindow(false) { Owner = this }.ShowDialog();
        }

        private async void Admin_Click(object sender, RoutedEventArgs e)
        {
            new AdminWindow { Owner = this }.ShowDialog();
            await vm.LoadAll(this);                    // каталог міг змінитися
        }

        private async void Logout_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Вийти із системи?", "Підтвердження",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                // повідомляємо сервер, але вихід не залежить від відповіді
                try { await ServerConnection.SendAsync("LOGOUT"); } catch { }
                AppState.CurrentUser = null;
                ServerConnection.Token = null;
                AppState.Cart.Clear();
                new LoginWindow().Show();
                Close();
            }
        }
    }
}
