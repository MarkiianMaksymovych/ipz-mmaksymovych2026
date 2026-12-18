using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace CarSeatShop
{
    /// <summary>
    /// Історія замовлень. Для покупця — власні замовлення з можливістю скасувати нове,
    /// для адміністратора — усі замовлення магазину зі зміною статусу.
    /// </summary>
    public partial class OrdersWindow : Window
    {
        private readonly bool _admin;

        public OrdersWindow(bool adminMode)
        {
            InitializeComponent();
            _admin = adminMode;
            if (_admin)
            {
                Title = "Замовлення магазину";
                tbTitle.Text = "Усі замовлення";
                colCustomer.Visibility = Visibility.Visible;
                btnCancel.Visibility = Visibility.Collapsed;
                panelAdmin.Visibility = Visibility.Visible;
                cbStatus.ItemsSource = AppState.OrderStatuses;
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadOrders();

        private async System.Threading.Tasks.Task LoadOrders(int? selectId = null)
        {
            var resp = await Api.Call(this, _admin ? "GET_ALL_ORDERS" : "GET_ORDERS");
            if (resp == null || !resp.IsOk) return;
            var orders = resp.DataAs<List<Order>>() ?? new List<Order>();
            gridOrders.ItemsSource = orders;
            gridOrders.SelectedItem = orders.FirstOrDefault(o => o.Id == selectId) ?? orders.FirstOrDefault();
            if (orders.Count == 0)
            {
                tbAddress.Text = "Замовлень ще немає.";
                gridItems.ItemsSource = null;
            }
        }

        private void Orders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (gridOrders.SelectedItem is Order o)
            {
                tbAddress.Text = (_admin ? $"Покупець: {o.CustomerName} ({o.CustomerLogin}).  " : "") +
                                 $"Адреса: {o.Address}.  Телефон: {o.Phone}";
                gridItems.ItemsSource = o.Items;
                if (_admin) cbStatus.SelectedItem = o.Status;
            }
        }

        private async void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (gridOrders.SelectedItem is not Order o)
            {
                MessageBox.Show(this, "Оберіть замовлення", "Замовлення");
                return;
            }
            if (MessageBox.Show(this, $"Скасувати замовлення №{o.Id}?", "Підтвердження",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            var resp = await Api.Call(this, "CANCEL_ORDER", new { id = o.Id });
            if (resp != null && resp.IsOk)
            {
                MessageBox.Show(this, resp.Message, "Готово");
                await LoadOrders(o.Id);
            }
        }

        private async void SetStatus_Click(object sender, RoutedEventArgs e)
        {
            if (gridOrders.SelectedItem is not Order o || cbStatus.SelectedItem is not string status)
            {
                MessageBox.Show(this, "Оберіть замовлення і новий статус", "Замовлення");
                return;
            }
            if (status == o.Status) return;

            var resp = await Api.Call(this, "SET_ORDER_STATUS", new { orderId = o.Id, status });
            if (resp != null && resp.IsOk) await LoadOrders(o.Id);
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            var id = (gridOrders.SelectedItem as Order)?.Id;
            await LoadOrders(id);
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
