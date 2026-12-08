using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;

namespace KATASystem_1_0.ViewModel.Backup_VM
{
    public class UC_Main_Backup_VM : ObservableObject
    {
        public ICommand Open_BackupRestoreCommand { get; }
        public ICommand Open_BackupSettingsCommand { get; }

        private object? _currentViewModelBackup;
        public object? CurrentViewModel_backup
        {
            get => _currentViewModelBackup;
            set => SetProperty(ref _currentViewModelBackup, value);
        }

        public UC_Main_Backup_VM()
        {
            Open_BackupRestoreCommand = new RelayCommand(Open_BackupRestore);
            Open_BackupSettingsCommand = new RelayCommand(Open_BackupSettings);

            // تهيئة الشاشة الافتراضية داخل التبويب الرئيسي دون إرسال رسالة تبويب أثناء الإنشاء
            CurrentViewModel_backup = App.Services.GetRequiredService<UC_Backup_Restore_VM>();
        }

        private void NavigateTo(object viewModel, string title)
        {
            WeakReferenceMessenger.Default.Send(new ChangeTitleMessag(title));
            WeakReferenceMessenger.Default.Send(new ToolbarMessage(false, viewModel));
        }

        public void Open_BackupRestore() => NavigateTo(App.Services.GetRequiredService<UC_Backup_Restore_VM>(), "النسخ الاحتياطي والاستعادة");
        public void Open_BackupSettings() => NavigateTo(App.Services.GetRequiredService<UC_Backup_Settings_VM>(), "إعدادات النسخ الاحتياطي");
    }
}