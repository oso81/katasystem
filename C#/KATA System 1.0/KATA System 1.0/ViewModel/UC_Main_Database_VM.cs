using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.ViewModel.Database_VM;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel
{
    public class UC_Main_Database_VM : ObservableObject
    {
        public ICommand Open_DatabaseConnectionCommand { get; }
        public ICommand Open_DatabaseMaintenanceCommand { get; }

        private object? _currentViewModelDb;
        public object? CurrentViewModel_db
        {
            get => _currentViewModelDb;
            set => SetProperty(ref _currentViewModelDb, value);
        }

        public UC_Main_Database_VM()
        {
            Open_DatabaseConnectionCommand = new RelayCommand(Open_DatabaseConnection);
            Open_DatabaseMaintenanceCommand = new RelayCommand(Open_DatabaseMaintenance);

            // تهيئة العرض الافتراضي داخل التبويب الرئيسي دون إرسال رسائل فتح تبويب فرعي أثناء الإنشاء
            CurrentViewModel_db = App.Services.GetRequiredService<UC_Database_Settings_VM>();
        }

        private void NavigateTo(object viewModel, string title)
        {
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(title));
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(false, viewModel));
        }

        public void Open_DatabaseConnection() => NavigateTo(App.Services.GetRequiredService<UC_Database_Settings_VM>(), "الاتصال بقاعدة البيانات");
        public void Open_DatabaseMaintenance() => NavigateTo(App.Services.GetRequiredService<UC_Database_Maintenance_VM>(), "ملفات وصيانة قاعدة البيانات");
    }
}