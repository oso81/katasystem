using KATASystem_1_0.ViewModel;
using System.Windows;
using System.Windows.Input;

namespace KATASystem_1_0.Views.Dialogs
{
    public partial class MessageWindow : Window
    {
        public MessageWindow(MessageWindowViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            viewModel.CloseWindowAction = () =>
            {
                if (IsVisible)
                {
                    base.DialogResult = true;
                    Close();
                }
            };

            Loaded += (_, _) =>
            {
                viewModel.RefreshThemeBrush();
                PrimaryActionButton.Focus();
            };
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }
    }
}