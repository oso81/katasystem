using System.Windows;
using System.Windows.Controls;

namespace KATASystem_1_0.Views.Dialogs
{
    /// <summary>نافذة إدخال نص بسيطة (مبنية بالكود)</summary>
    public static class InputDialog
    {
        public static string? Ask(string title, string prompt)
        {
            var box = new TextBox { Height = 32, Margin = new Thickness(0, 8, 0, 12), VerticalContentAlignment = VerticalAlignment.Center };
            var ok = new Button { Content = "موافق", Width = 90, Height = 32, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "إلغاء", Width = 90, Height = 32, IsCancel = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Children = { ok, cancel } };
            var panel = new StackPanel { Margin = new Thickness(20), Children = { new TextBlock { Text = prompt }, box, buttons } };
            var win = new Window
            {
                Title = title, Content = panel, Width = 380, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, FlowDirection = FlowDirection.RightToLeft
            };
            ok.Click += (_, _) => win.DialogResult = true;
            win.Loaded += (_, _) => box.Focus();
            return win.ShowDialog() == true ? box.Text : null;
        }
    }

    /// <summary>تغيير كلمة المرور الإجباري بعد الدخول</summary>
    public class ForceChangePasswordWindow : Window
    {
        private readonly PasswordBox _current = new() { Height = 32, Margin = new Thickness(0, 4, 0, 10) };
        private readonly PasswordBox _new = new() { Height = 32, Margin = new Thickness(0, 4, 0, 10) };
        private readonly PasswordBox _confirm = new() { Height = 32, Margin = new Thickness(0, 4, 0, 10) };
        private readonly TextBlock _error = new() { Foreground = System.Windows.Media.Brushes.Firebrick, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

        public ForceChangePasswordWindow(Func<string, string, string, Task<string?>> change)
        {
            Title = "تغيير كلمة المرور"; Width = 400; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen; FlowDirection = FlowDirection.RightToLeft;
            var ok = new Button { Content = "تغيير", Width = 100, Height = 34, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "خروج", Width = 100, Height = 34, IsCancel = true };
            Content = new StackPanel
            {
                Margin = new Thickness(22),
                Children =
                {
                    new TextBlock { Text = "يجب تغيير كلمة المرور قبل المتابعة.", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) },
                    new TextBlock { Text = "كلمة المرور الحالية" }, _current,
                    new TextBlock { Text = "كلمة المرور الجديدة" }, _new,
                    new TextBlock { Text = "تأكيد كلمة المرور الجديدة" }, _confirm,
                    _error,
                    new StackPanel { Orientation = Orientation.Horizontal, Children = { ok, cancel } }
                }
            };
            ok.Click += async (_, _) =>
            {
                if (_new.Password != _confirm.Password) { _error.Text = "كلمة المرور الجديدة وتأكيدها غير متطابقتين."; return; }
                ok.IsEnabled = false;
                var err = await change(_current.Password, _new.Password, _confirm.Password);
                ok.IsEnabled = true;
                if (err == null) DialogResult = true; else _error.Text = err;
            };
            Loaded += (_, _) => _current.Focus();
        }
    }
}
