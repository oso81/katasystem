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

        // =====================================================================
        // Action Commands (DependencyProperties for MVVM Binding in any View)
        // =====================================================================

        public static readonly DependencyProperty NewCommandProperty =
            DependencyProperty.Register(nameof(NewCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? NewCommand
        {
            get => (ICommand?)GetValue(NewCommandProperty);
            set => SetValue(NewCommandProperty, value);
        }

        public static readonly DependencyProperty SaveCommandProperty =
            DependencyProperty.Register(nameof(SaveCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? SaveCommand
        {
            get => (ICommand?)GetValue(SaveCommandProperty);
            set => SetValue(SaveCommandProperty, value);
        }

        public static readonly DependencyProperty EditCommandProperty =
            DependencyProperty.Register(nameof(EditCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? EditCommand
        {
            get => (ICommand?)GetValue(EditCommandProperty);
            set => SetValue(EditCommandProperty, value);
        }

        public static readonly DependencyProperty DeleteCommandProperty =
            DependencyProperty.Register(nameof(DeleteCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? DeleteCommand
        {
            get => (ICommand?)GetValue(DeleteCommandProperty);
            set => SetValue(DeleteCommandProperty, value);
        }

        public static readonly DependencyProperty PrintCommandProperty =
            DependencyProperty.Register(nameof(PrintCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? PrintCommand
        {
            get => (ICommand?)GetValue(PrintCommandProperty);
            set => SetValue(PrintCommandProperty, value);
        }

        // =====================================================================
        // Navigation & Search Commands
        // =====================================================================

        public static readonly DependencyProperty FirstCommandProperty =
            DependencyProperty.Register(nameof(FirstCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? FirstCommand
        {
            get => (ICommand?)GetValue(FirstCommandProperty);
            set => SetValue(FirstCommandProperty, value);
        }

        public static readonly DependencyProperty PreviousCommandProperty =
            DependencyProperty.Register(nameof(PreviousCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? PreviousCommand
        {
            get => (ICommand?)GetValue(PreviousCommandProperty);
            set => SetValue(PreviousCommandProperty, value);
        }

        public static readonly DependencyProperty NextCommandProperty =
            DependencyProperty.Register(nameof(NextCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? NextCommand
        {
            get => (ICommand?)GetValue(NextCommandProperty);
            set => SetValue(NextCommandProperty, value);
        }

        public static readonly DependencyProperty LastCommandProperty =
            DependencyProperty.Register(nameof(LastCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? LastCommand
        {
            get => (ICommand?)GetValue(LastCommandProperty);
            set => SetValue(LastCommandProperty, value);
        }

        public static readonly DependencyProperty SearchCommandProperty =
            DependencyProperty.Register(nameof(SearchCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? SearchCommand
        {
            get => (ICommand?)GetValue(SearchCommandProperty);
            set => SetValue(SearchCommandProperty, value);
        }

        public static readonly DependencyProperty SearchTextProperty =
            DependencyProperty.Register(
                nameof(SearchText),
                typeof(string),
                typeof(UC_Record_Toolbar),
                new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public string SearchText
        {
            get => (string)GetValue(SearchTextProperty);
            set => SetValue(SearchTextProperty, value);
        }

        // =====================================================================
        // Utility Commands (Export / List)
        // =====================================================================

        public static readonly DependencyProperty ExportCommandProperty =
            DependencyProperty.Register(nameof(ExportCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? ExportCommand
        {
            get => (ICommand?)GetValue(ExportCommandProperty);
            set => SetValue(ExportCommandProperty, value);
        }

        public static readonly DependencyProperty ListCommandProperty =
            DependencyProperty.Register(nameof(ListCommand), typeof(ICommand), typeof(UC_Record_Toolbar));

        public ICommand? ListCommand
        {
            get => (ICommand?)GetValue(ListCommandProperty);
            set => SetValue(ListCommandProperty, value);
        }

        // =====================================================================
        // Visibility Toggles (Optional per screen)
        // =====================================================================

        public static readonly DependencyProperty ShowNewProperty =
            DependencyProperty.Register(nameof(ShowNew), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowNew { get => (bool)GetValue(ShowNewProperty); set => SetValue(ShowNewProperty, value); }

        public static readonly DependencyProperty ShowSaveProperty =
            DependencyProperty.Register(nameof(ShowSave), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowSave { get => (bool)GetValue(ShowSaveProperty); set => SetValue(ShowSaveProperty, value); }

        public static readonly DependencyProperty ShowEditProperty =
            DependencyProperty.Register(nameof(ShowEdit), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowEdit { get => (bool)GetValue(ShowEditProperty); set => SetValue(ShowEditProperty, value); }

        public static readonly DependencyProperty ShowDeleteProperty =
            DependencyProperty.Register(nameof(ShowDelete), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowDelete { get => (bool)GetValue(ShowDeleteProperty); set => SetValue(ShowDeleteProperty, value); }

        public static readonly DependencyProperty ShowPrintProperty =
            DependencyProperty.Register(nameof(ShowPrint), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowPrint { get => (bool)GetValue(ShowPrintProperty); set => SetValue(ShowPrintProperty, value); }

        public static readonly DependencyProperty ShowNavigationProperty =
            DependencyProperty.Register(nameof(ShowNavigation), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowNavigation { get => (bool)GetValue(ShowNavigationProperty); set => SetValue(ShowNavigationProperty, value); }

        public static readonly DependencyProperty ShowExportProperty =
            DependencyProperty.Register(nameof(ShowExport), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowExport { get => (bool)GetValue(ShowExportProperty); set => SetValue(ShowExportProperty, value); }

        public static readonly DependencyProperty ShowListProperty =
            DependencyProperty.Register(nameof(ShowList), typeof(bool), typeof(UC_Record_Toolbar), new PropertyMetadata(true));
        public bool ShowList { get => (bool)GetValue(ShowListProperty); set => SetValue(ShowListProperty, value); }
    }
}