using System;
using System.Windows;

namespace CarSeatShop
{
    public partial class RegistrationWindow : Window
    {
        public RegistrationWindow()
        {
            InitializeComponent();
            DataContext = new User();
        }

        private async void Register_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var u = (User)DataContext;
                if (string.IsNullOrWhiteSpace(u.Login) || string.IsNullOrEmpty(pbPassword.Password) ||
                    string.IsNullOrWhiteSpace(u.FirstName) || string.IsNullOrWhiteSpace(u.LastName))
                {
                    MessageBox.Show("Не заповнені обов'язкові поля", "Помилка");
                    return;
                }
                if (pbPassword.Password != pbRepeat.Password)
                {
                    MessageBox.Show("Паролі не збігаються", "Помилка");
                    return;
                }
                IsEnabled = false;
                // надсилання запиту реєстрації на сервер
                var resp = await ServerConnection.SendAsync("REGISTER", new
                {
                    login = u.Login,
                    password = pbPassword.Password,
                    firstName = u.FirstName,
                    lastName = u.LastName,
                    email = u.Email,
                    phone = u.Phone
                });
                if (!resp.IsOk)
                {
                    MessageBox.Show(resp.Message, "Помилка реєстрації");
                    return;
                }
                MessageBox.Show(resp.Message, "Готово");
                Back_Click(sender, e);
            }
            catch (TimeoutException ex) { MessageBox.Show(ex.Message, "Збій зв'язку"); }
            catch (System.Net.Sockets.SocketException)
            {
                MessageBox.Show("Не вдалося підключитися до сервера. Перевірте, чи запущено сервер.", "Збій зв'язку");
            }
            catch (Exception ex) { MessageBox.Show("Помилка: " + ex.Message); }
            finally { IsEnabled = true; }
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            new LoginWindow().Show();
            Close();
        }
    }
}