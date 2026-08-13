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
    /// Interaction logic for UC_supp_man.xaml
    /// </summary>
    public partial class UC_supp_man : UserControl
    {
        public UC_supp_man()
        {
            InitializeComponent();
            DataContext = new UC_supp_man_VM();
        }
    }
}
