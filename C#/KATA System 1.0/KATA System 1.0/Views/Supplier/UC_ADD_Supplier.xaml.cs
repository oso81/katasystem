using KATASystem_1_0.ViewModel;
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


namespace KATASystem_1_0.Views
{
    /// <summary>
    /// Interaction logic for UC_ADD_Supplier.xaml
    /// </summary>
    public partial class UC_ADD_Supplier : UserControl
    {
        public UC_ADD_Supplier()
        {
            InitializeComponent();
            tex_name.Focus();//نقل المواشر الية
            DataContext = new UC_ADD_Supplier_VM();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {

        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {

        }

        private void ComboBox_SelectionChanged()
        {

        }

        private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {

        }

        private void tex_name_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) {
                var element = sender as UIElement;
                if (element != null)
                {
                    element.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                }
            }
        }
    }
}
