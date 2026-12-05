using System.Windows;

namespace KATASystem_1_0.Helpers
{
    /// <summary>
    /// وسيط ربط (Binding Proxy) للعناصر التي لا توجد في الشجرة المرئية ولا ترث DataContext،
    /// مثل DataGridComboBoxColumn، حتى تصل إلى خصائص الـ ViewModel.
    /// </summary>
    public class BindingProxy : Freezable
    {
        protected override Freezable CreateInstanceCore() => new BindingProxy();

        public object? Data
        {
            get => GetValue(DataProperty);
            set => SetValue(DataProperty, value);
        }

        public static readonly DependencyProperty DataProperty =
            DependencyProperty.Register(nameof(Data), typeof(object), typeof(BindingProxy), new UIPropertyMetadata(null));
    }
}
