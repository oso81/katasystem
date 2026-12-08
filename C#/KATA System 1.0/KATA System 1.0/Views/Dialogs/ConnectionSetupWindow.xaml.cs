using System.Windows;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.Views.Dialogs
{
    public partial class ConnectionSetupWindow : Window
    {
        public ConnectionSetupWindow()
        {
            InitializeComponent();
            var cfg = ConnectionConfig.Load();
            ServerBox.Text = cfg.ServerName;
            DatabaseBox.Text = cfg.DatabaseName;
            WinAuthRadio.IsChecked = cfg.WindowsAuth;
            SqlAuthRadio.IsChecked = !cfg.WindowsAuth;
            UserBox.Text = cfg.UserName;
            PassBox.Password = cfg.Password;
            UpdateSqlFields();
        }

        private void AuthChanged(object sender, RoutedEventArgs e) => UpdateSqlFields();

        private void UpdateSqlFields()
        {
            if (UserBox == null || PassBox == null || SqlAuthRadio == null) return;
            var sql = SqlAuthRadio.IsChecked == true;
            UserBox.IsEnabled = sql;
            PassBox.IsEnabled = sql;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Text = string.Empty;
            try
            {
                var dto = new ConnectionSettingsDto
                {
                    ServerName = ServerBox.Text,
                    DatabaseName = DatabaseBox.Text,
                    WindowsAuth = WinAuthRadio.IsChecked == true,
                    UserName = UserBox.Text,
                    Password = PassBox.Password
                };
                ConnectionConfig.Save(dto);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.GetBaseException().Message;
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
