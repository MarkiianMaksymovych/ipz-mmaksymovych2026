using System;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;

namespace CarSeatShop
{
    /// <summary>
    /// Обгортка над ServerConnection для вікон: надсилає запит і показує
    /// користувачу повідомлення про збій зв'язку або помилку сервера.
    /// </summary>
    public static class Api
    {
        /// <summary>
        /// Повертає відповідь сервера або null, якщо зв'язку немає.
        /// Якщо showError = true і сервер повернув ERROR — показує текст помилки.
        /// </summary>
        public static async Task<ServerResponse?> Call(Window owner, string command, object? data = null,
                                                      bool showError = true)
        {
            owner.Cursor = System.Windows.Input.Cursors.Wait;
            try
            {
                var resp = await ServerConnection.SendAsync(command, data);
                if (!resp.IsOk && showError)
                    MessageBox.Show(owner, resp.Message, "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return resp;
            }
            catch (TimeoutException ex)
            {
                MessageBox.Show(owner, ex.Message, "Збій зв'язку", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (SocketException)
            {
                MessageBox.Show(owner, "Не вдалося підключитися до сервера. Перевірте, чи запущено сервер.",
                    "Збій зв'язку", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, "Помилка обміну з сервером: " + ex.Message, "Помилка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                owner.Cursor = null;
            }
            return null;
        }
    }
}
