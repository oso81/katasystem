using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace KATASystem_1_0.Views.Settings
{
    /// <summary>
    /// Interaction logic for UC_Users_Permissions.xaml
    /// </summary>
    public partial class UC_Users_Permissions : UserControl
    {
        public UC_Users_Permissions()
        {
            InitializeComponent();
            DataContextChanged += (_, e) =>
            {
                if (e.NewValue is KATASystem_1_0.ViewModel.Settings_VM.UC_Users_Permissions_VM vm)
                    vm.PasswordsCleared += () => Dispatcher.Invoke(() =>
                    {
                        NewUserPasswordBox.Clear(); ConfirmUserPasswordBox.Clear(); CurrentPasswordBox.Clear();
                        NewPasswordBox.Clear(); ConfirmNewPasswordBox.Clear();
                    });
            };
        }

        // PasswordBox لا يدعم الربط، فننقل القيمة إلى الـViewModel عند كل تغيير
        private void PwChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is not KATASystem_1_0.ViewModel.Settings_VM.UC_Users_Permissions_VM vm || sender is not PasswordBox pb) return;
            switch (pb.Name)
            {
                case nameof(NewUserPasswordBox): vm.NewUserPassword = pb.Password; break;
                case nameof(ConfirmUserPasswordBox): vm.ConfirmUserPassword = pb.Password; break;
                case nameof(CurrentPasswordBox): vm.CurrentPassword = pb.Password; break;
                case nameof(NewPasswordBox): vm.NewPassword = pb.Password; break;
                case nameof(ConfirmNewPasswordBox): vm.ConfirmNewPassword = pb.Password; break;
            }
        }
    }
}
