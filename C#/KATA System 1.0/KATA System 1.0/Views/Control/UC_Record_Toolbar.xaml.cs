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

namespace KATASystem_1_0.Views.Control
{
    /// <summary>
    /// Interaction logic for UC_Record_Toolbar.xaml
    /// </summary>
    public partial class UC_Record_Toolbar : UserControl
    {
        public UC_Record_Toolbar()
        {
            InitializeComponent();
        }
        //Add
        public ICommand Add_command
        {
            get => (ICommand)GetValue(Add_CommandProperty);
            set => SetValue(Add_CommandProperty,value);
        }
        public static readonly DependencyProperty Add_CommandProperty =
            DependencyProperty.Register(
                nameof(Add_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );
        public bool Add_CommandEnabled
        {
            get => (bool)GetValue(add_CommandEnabledProperty);
            set => SetValue(add_CommandEnabledProperty, value);
        }
        public static readonly DependencyProperty add_CommandEnabledProperty =
           DependencyProperty.Register(
               nameof(Add_CommandEnabled),
               typeof(bool),
               typeof(UC_Record_Toolbar),
               new PropertyMetadata(true)
           );

        //Edit
        public ICommand Edit_command
        {
            get => (ICommand)GetValue(Edit_CommandProperty);
            set => SetValue(Edit_CommandProperty, value);
        }
        public static readonly DependencyProperty Edit_CommandProperty =
            DependencyProperty.Register(
                nameof(Edit_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );

        public bool Edit_CommandEnabled
        {
            get => (bool)GetValue(Edit_CommandEnabledProperty);
            set => SetValue(Edit_CommandEnabledProperty, value);
        }
        public static readonly DependencyProperty Edit_CommandEnabledProperty =
           DependencyProperty.Register(
               nameof(Edit_CommandEnabled),
               typeof(bool),
               typeof(UC_Record_Toolbar),
               new PropertyMetadata(true)
           );

        //new
        public ICommand new_command
        {
            get => (ICommand)GetValue(new_CommandProperty);
            set => SetValue(new_CommandProperty, value);
        }
        public static readonly DependencyProperty new_CommandProperty =
            DependencyProperty.Register(
                nameof(new_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );
        //delet
        public ICommand delet_command
        {
            get => (ICommand)GetValue(delet_CommandProperty);
            set => SetValue(delet_CommandProperty, value);
        }
        public static readonly DependencyProperty delet_CommandProperty =
            DependencyProperty.Register(
                nameof(delet_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );

        public bool delet_CommandEnabled
        {
            get => (bool)GetValue(delet_CommandEnabledProperty);
            set => SetValue(delet_CommandEnabledProperty, value);
        }
        public static readonly DependencyProperty delet_CommandEnabledProperty =
           DependencyProperty.Register(
               nameof(delet_CommandEnabled),
               typeof(bool),
               typeof(UC_Record_Toolbar),
               new PropertyMetadata(true)
           );

        //Frist
           public ICommand Frist_command
        {
            get => (ICommand)GetValue(Frist_CommandProperty);
            set => SetValue(Frist_CommandProperty, value);
        }
        public static readonly DependencyProperty Frist_CommandProperty =
            DependencyProperty.Register(
                nameof(Frist_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );

        // Previous
        public ICommand Previous_command
        {
            get => (ICommand)GetValue(Previous_CommandProperty);
            set => SetValue(Previous_CommandProperty, value);
        }
        public static readonly DependencyProperty Previous_CommandProperty =
            DependencyProperty.Register(
                nameof(Previous_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );

        //Next
        public ICommand Next_command
        {
            get => (ICommand)GetValue(Next_CommandProperty);
            set => SetValue(Next_CommandProperty, value);
        }
        public static readonly DependencyProperty Next_CommandProperty =
            DependencyProperty.Register(
                nameof(Next_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );
        //Last
        public ICommand Last_command
        {
            get => (ICommand)GetValue(Last_CommandProperty);
            set => SetValue(Last_CommandProperty, value);
        }
        public static readonly DependencyProperty Last_CommandProperty =
            DependencyProperty.Register(
                nameof(Last_command),
                typeof(ICommand),
                typeof(UC_Record_Toolbar)
            );

        //text id
        public int Textid
        {
            get => (int)GetValue(TextidProperty);
            set => SetValue(TextidProperty, value);
        }
        public static readonly DependencyProperty TextidProperty =
           DependencyProperty.Register(
               nameof(Textid),
               typeof(int),
               typeof(UC_Record_Toolbar),
               new PropertyMetadata(0)
           );
    }
}
