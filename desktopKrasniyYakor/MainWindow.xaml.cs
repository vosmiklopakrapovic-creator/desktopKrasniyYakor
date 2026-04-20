using Supabase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace desktopKrasniyYakor
{
    /// <summary>
    /// Логика взаимодействия для MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private Client _supabase;
        public MainWindow()
        {
            InitializeComponent();
            SupabaseConnect();
        }
        public async void SupabaseConnect()
        {
            try
            {
                var url = "https://rjnvuainnsndymlnvdal.supabase.co";
                var key = "sb_publishable_wBWK4lvQoDTCoHOFZMtl7A_TsycEzvP";

                var options = new SupabaseOptions
                {
                    AutoConnectRealtime = true,
                    AutoRefreshToken = true,
                    
                };

                _supabase = new Client(url, key, options);
                await _supabase.InitializeAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка подключения: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private async void btnAuth_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Блокируем кнопку, пока идет авторизация
                btnAuth.IsEnabled = false;
                btnAuth.Content = "Вход...";

                string login = txtLogin.Text.Trim();
                string password = txtPassword.Password;

                // Проверяем, что поля не пустые
                if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
                {
                    MessageBox.Show("Пожалуйста, введите логин и пароль", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    btnAuth.IsEnabled = true;
                    btnAuth.Content = "Авторизоваться";
                    return;
                }

                // Пытаемся авторизоваться
                var response = await _supabase.Auth.SignIn(login, password);

                if (response != null && response.User != null)
                {
                    // Успешная авторизация
                    MessageBox.Show($"Добро пожаловать, {response.User.Email}!", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);

                    // Здесь открываешь главное окно с отчетностью
                    // Например:
                    var reportWindow = new ReportWindow(_supabase, response.User);
                    reportWindow.Show();
                    this.Close();

                    // Пока просто показываем сообщение
                    btnAuth.Content = "Авторизоваться";
                }
                else
                {
                    MessageBox.Show("Неверный логин или пароль", "Ошибка авторизации",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    btnAuth.IsEnabled = true;
                    btnAuth.Content = "Авторизоваться";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка авторизации: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                btnAuth.IsEnabled = true;
                btnAuth.Content = "Авторизоваться";
            }
        }

        
    }
}
