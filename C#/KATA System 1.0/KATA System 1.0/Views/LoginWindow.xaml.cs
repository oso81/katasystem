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
using System.Windows.Shapes;

namespace KATASystem_1_0.Views
{
    /// <summary>
    /// Interaction logic for LoginWindow.xaml
    /// </summary>
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
            Loaded += (_, _) => UsernameInput.Focus();
            // Enter في حقل كلمة المرور ينفّذ الدخول
            PasswordInput.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter && DataContext is KATASystem_1_0.ViewModel.LoginViewModel vm && vm.LoginCommand.CanExecute(PasswordInput))
                    vm.LoginCommand.Execute(PasswordInput);
            };
            MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not (TextBox or PasswordBox or Button)) { try { DragMove(); } catch { } } };
        }
    }
}
