using System;
using System.Windows;

namespace CarSeatShop
{
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
            DataContext = new User();
        }

        private async void Login_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var user = (User)DataContext;
                if (string.IsNullOrWhiteSpace(user.Login) || string.IsNullOrEmpty(pbPassword.Password))
                {
                    MessageBox.Show("Введіть логін і пароль.", "Помилка");
                    return;
                }

                IsEnabled = false;
                // запит авторизації на сервер (відповідь протягом 3 с)
                var resp = await ServerConnection.SendAsync("LOGIN",
                    new { login = user.Login, password = pbPassword.Password });
                if (!resp.IsOk)
                {
                    MessageBox.Show(resp.Message, "Помилка входу");
                    return;
                }

                var data = resp.DataAs<LoginResult>();
                ServerConnection.Token = data.Token;
                AppState.CurrentUser = data.User;
                new CatalogWindow().Show();
                Close();
            }
            catch (TimeoutException ex)
            {
                MessageBox.Show(ex.Message, "Збій зв'язку");
            }
            catch (System.Net.Sockets.SocketException)
            {
                MessageBox.Show("Не вдалося підключитися до сервера. Перевірте, чи запущено сервер.", "Збій зв'язку");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка входу: " + ex.Message, "Помилка");
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private class LoginResult
        {
            public string Token { get; set; }
            public User User { get; set; }
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                new RegistrationWindow().Show();
                Close();
            }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }
    }
}