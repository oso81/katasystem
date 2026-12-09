using KATASystem_1_0.ViewModel;
using KATASystem_1_0.Views.Services;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace KATASystem_1_0
{
    public partial class MainWindow : Window
    {
        private bool _isSidebarCollapsed;

        public MainWindow() : this(null)
        {
        }

        public MainWindow(MainViewModel? viewModel)
        {
            InitializeComponent();
            var culture = (CultureInfo)new CultureInfo("en-US").Clone();
            culture.DateTimeFormat.ShortDatePattern = "yyyy/MM/dd";
            culture.DateTimeFormat.DateSeparator = "/";
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;

            DataContext = viewModel ?? new MainViewModel();
            Activated += (_, _) => (DataContext as MainViewModel)?.MarkAsActiveTarget();

            SetSidebarCollapsed(ThemeManager.IsCompactSidebar);
        }

        public void SetSidebarCollapsed(bool collapsed)
        {
            _isSidebarCollapsed = collapsed;
            ApplySidebarState();
        }

        public void UpdateSidebarWidthForFontSize()
        {
            if (!_isSidebarCollapsed)
            {
                SidebarColumn.Width = new GridLength(GetExpandedSidebarWidth());
            }
        }

        private static double GetExpandedSidebarWidth()
        {
            int extra = Math.Max(0, ThemeManager.CurrentFontSize - ThemeManager.DefaultFontSize);
            return 205 + extra * 8;
        }

        private void ApplySidebarState()
        {
            SidebarColumn.Width = _isSidebarCollapsed
                ? new GridLength(64)
                : new GridLength(GetExpandedSidebarWidth());
            var textVisibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

            SidebarLogoPanel.Visibility = textVisibility;
            MainMenuHeader.Visibility = textVisibility;
            SystemMenuHeader.Visibility = textVisibility;
            SidebarLogoutText.Visibility = textVisibility;
            SidebarFooterText.Visibility = textVisibility;

            foreach (var child in SidebarMenuStack.Children)
            {
                if (child is Button btn && btn.Content is StackPanel panel && panel.Children.Count > 1)
                {
                    panel.Children[1].Visibility = textVisibility;
                }
            }
        }

        private void SidebarToggleButton_Click(object sender, RoutedEventArgs e)
        {
            SetSidebarCollapsed(!_isSidebarCollapsed);
        }

        private void TabsScrollViewer_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset - e.Delta);
                e.Handled = true;
            }
        }
    }
}















