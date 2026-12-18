using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace CarSeatShop
{
    public partial class CartWindow : Window
    {
        private CartViewModel vm = new CartViewModel();

        public CartWindow()
        {
            InitializeComponent();
            DataContext = vm;
        }

        private void Grid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            // перерахунок після завершення редагування кількості
            Dispatcher.BeginInvoke(new Action(vm.Recalc), DispatcherPriority.Background);
        }

        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            if (gridCart.SelectedItem is CartItem item)
            {
                AppState.Cart.Remove(item);
                vm.Recalc();
            }
            else MessageBox.Show(this, "Оберіть позицію, яку потрібно видалити", "Кошик");
        }

        private async void Order_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                gridCart.CommitEdit(DataGridEditingUnit.Row, true);
                vm.Recalc();

                if (vm.Items.Count == 0) { MessageBox.Show(this, "Кошик порожній"); return; }
                if (string.IsNullOrWhiteSpace(vm.Address) || string.IsNullOrWhiteSpace(vm.Phone) ||
                    vm.Delivery == null || vm.Payment == null)
                {
                    MessageBox.Show(this, "Заповніть адресу, телефон, спосіб доставки й оплати", "Помилка");
                    return;
                }
                if (!System.Text.RegularExpressions.Regex.IsMatch(vm.Phone.Trim(), @"^\+?\d{10,12}$"))
                {
                    MessageBox.Show(this, "Телефон має містити 10–12 цифр, наприклад +380671234567", "Помилка");
                    return;
                }
                foreach (var i in vm.Items)
                    if (i.Quantity < 1 || i.Quantity > i.Seat.Stock)
                    {
                        MessageBox.Show(this, $"Некоректна кількість для «{i.Seat.Name}» (доступно {i.Seat.Stock} шт.)");
                        return;
                    }

                IsEnabled = false;
                // надсилання замовлення на сервер (команда CREATE_ORDER)
                var resp = await Api.Call(this, "CREATE_ORDER", new
                {
                    items = vm.Items.Select(i => new { seatId = i.Seat.Id, quantity = i.Quantity }).ToArray(),
                    delivery = vm.Delivery,
                    payment = vm.Payment,
                    address = vm.Address.Trim(),
                    phone = vm.Phone.Trim()
                });
                if (resp == null || !resp.IsOk) return;

                MessageBox.Show(this, resp.Message + ". Сума: " + vm.TotalSum + " грн", "Готово",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                AppState.Cart.Clear();
                vm.Recalc();
                DialogResult = true;   // каталог оновить залишки
            }
            catch (Exception ex) { MessageBox.Show(this, "Помилка: " + ex.Message); }
            finally { IsEnabled = true; }
        }

        private void Back_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
