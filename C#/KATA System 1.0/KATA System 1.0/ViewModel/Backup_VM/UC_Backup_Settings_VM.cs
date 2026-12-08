using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Backup_VM
{
    /// <summary>إعدادات النسخ: المسار الأساسي والبديل والضغط وعدد النسخ المحتفظ بها مفعّلة. الجدولة والنسخ عند الإغلاق والتنبيه غير مفعّلة بعد.</summary>
    public partial class UC_Backup_Settings_VM : ObservableObject
    {
        private const string Title = "إعدادات النسخ الاحتياطي";
        private readonly IBackupService _svc;
        private readonly IMessageService _msg;

        public UC_Backup_Settings_VM(IBackupService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            BrowsePrimaryPathCommand = new RelayCommand(() => { var p = Pick(); if (p != null) PrimaryBackupPath = p; });
            BrowseSecondaryPathCommand = new RelayCommand(() => { var p = Pick(); if (p != null) SecondaryBackupPath = p; });
            SaveBackupSettingsCommand = new AsyncRelayCommand(SaveAsync);
            BackupFrequencies = new ObservableCollection<string> { "يدوي فقط" };
            _selectedBackupFrequency = BackupFrequencies[0];
            _ = LoadAsync();
        }

        public ObservableCollection<string> BackupFrequencies { get; }
        public IRelayCommand BrowsePrimaryPathCommand { get; }
        public IRelayCommand BrowseSecondaryPathCommand { get; }
        public IAsyncRelayCommand SaveBackupSettingsCommand { get; }

        [ObservableProperty] private bool _enableAutoBackup;
        [ObservableProperty] private bool _backupOnExit;
        [ObservableProperty] private bool _compressBackups;
        [ObservableProperty] private bool _alertOnBackupFailure;
        [ObservableProperty] private string _selectedBackupFrequency;
        [ObservableProperty] private int _maxBackupCopies;
        [ObservableProperty] private string _primaryBackupPath = string.Empty;
        [ObservableProperty] private string _secondaryBackupPath = string.Empty;

        private static string? Pick()
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = "اختر المجلد" };
            return d.ShowDialog() == true ? d.FolderName : null;
        }

        private async Task LoadAsync()
        {
            try
            {
                var s = await _svc.GetSettingsAsync();
                PrimaryBackupPath = s.PrimaryPath; SecondaryBackupPath = s.SecondaryPath; CompressBackups = s.Compress; MaxBackupCopies = s.MaxCopies;
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل الإعدادات.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task SaveAsync()
        {
            try
            {
                await _svc.SaveSettingsAsync(new BackupSettingsDto { PrimaryPath = PrimaryBackupPath, SecondaryPath = SecondaryBackupPath, Compress = CompressBackups, MaxCopies = MaxBackupCopies });
                _msg.Show("تم حفظ إعدادات النسخ الاحتياطي.", Title, MessageType.Success);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر حفظ الإعدادات.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
