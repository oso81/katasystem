using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Backup_VM
{
    public class BackupHistoryRow
    {
        public DateTime CreatedAt { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string FileSize { get; set; } = "-";
        public string BackupType { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = "-";
        public string Note { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    public partial class UC_Backup_Restore_VM : ObservableObject
    {
        private const string Title = "النسخ الاحتياطي والاستعادة";
        private readonly IBackupService _svc;
        private readonly IMessageService _msg;

        public UC_Backup_Restore_VM(IBackupService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            BrowseBackupFolderCommand = new RelayCommand(BrowseFolder);
            BrowseRestoreFileCommand = new RelayCommand(BrowseFile);
            CreateBackupNowCommand = new AsyncRelayCommand(BackupAsync);
            RestoreBackupCommand = new AsyncRelayCommand(RestoreAsync);
            RefreshHistoryCommand = new AsyncRelayCommand(LoadAsync);
            _ = InitAsync();
        }

        public ObservableCollection<BackupHistoryRow> BackupHistory { get; } = new();
        public IRelayCommand BrowseBackupFolderCommand { get; }
        public IRelayCommand BrowseRestoreFileCommand { get; }
        public IAsyncRelayCommand CreateBackupNowCommand { get; }
        public IAsyncRelayCommand RestoreBackupCommand { get; }
        public IAsyncRelayCommand RefreshHistoryCommand { get; }

        [ObservableProperty] private string _backupFolderPath = string.Empty;
        [ObservableProperty] private string _restoreFilePath = string.Empty;
        [ObservableProperty] private string _backupNote = string.Empty;
        [ObservableProperty] private BackupHistoryRow? _selectedBackupRecord;

        private async Task InitAsync()
        {
            try { BackupFolderPath = await _svc.GetDefaultFolderAsync(); await LoadAsync(); }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل الشاشة.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private static string Size(long b) => b <= 0 ? "-" : b >= 1048576 ? $"{b / 1048576.0:N1} MB" : $"{b / 1024.0:N0} KB";

        private async Task LoadAsync()
        {
            try
            {
                var list = await _svc.GetHistoryAsync();
                BackupHistory.Clear();
                foreach (var b in list)
                    BackupHistory.Add(new BackupHistoryRow
                    {
                        CreatedAt = b.CreatedAt, FileName = b.FileName, FilePath = b.FilePath ?? string.Empty, FileSize = Size(b.SizeBytes),
                        BackupType = b.Type switch { Core.Models.BackupType.Manual => "يدوي", Core.Models.BackupType.Scheduled => "مجدول", _ => "استعادة" },
                        CreatedBy = b.UserName ?? "-", Note = b.Status == BackupStatus.Failed ? (b.ErrorMessage ?? b.Notes ?? "") : (b.Notes ?? ""),
                        Status = b.Status == BackupStatus.Success ? "نجاح" : "فشل"
                    });
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل سجل النسخ.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private void BrowseFolder()
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "اختر مجلد حفظ النسخة (على جهاز خادم SQL)" };
            if (dlg.ShowDialog() == true) BackupFolderPath = dlg.FolderName;
        }

        private void BrowseFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "نسخة احتياطية (*.bak)|*.bak", Title = "اختر ملف النسخة" };
            if (dlg.ShowDialog() == true) RestoreFilePath = dlg.FileName;
        }

        private async Task BackupAsync()
        {
            try
            {
                var r = await _svc.CreateBackupAsync(BackupFolderPath, BackupNote);
                BackupNote = string.Empty;
                await LoadAsync();
                _msg.Show($"تم إنشاء النسخة:\n{r.FilePath}" + (r.Warnings.Count > 0 ? "\n\nتنبيهات:\n" + string.Join("\n", r.Warnings) : ""), Title, r.Warnings.Count > 0 ? MessageType.Warning : MessageType.Success);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); await LoadAsync(); }
            catch (Exception ex) { _msg.Show("تعذر إنشاء النسخة.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task RestoreAsync()
        {
            if (string.IsNullOrWhiteSpace(RestoreFilePath)) { _msg.Show("اختر ملف النسخة (.bak) أولاً.", Title, MessageType.Warning); return; }
            var ask = _msg.Show("ستُستبدل كل البيانات الحالية بمحتوى هذه النسخة، وسيُفصل أي مستخدم متصل بالقاعدة. تؤخذ نسخة أمان تلقائية قبل الاستعادة. هل أنت متأكد؟", "تأكيد الاستعادة", MessageType.Question, MessageBoxButtons.YesNo);
            if (ask != DialogResult.Yes) return;
            var ask2 = _msg.Show($"تأكيد أخير: استعادة الملف\n{RestoreFilePath}", "تأكيد الاستعادة", MessageType.Question, MessageBoxButtons.YesNo);
            if (ask2 != DialogResult.Yes) return;
            try
            {
                await _svc.RestoreAsync(RestoreFilePath);
                RestoreFilePath = string.Empty;
                await LoadAsync();
                _msg.Show("تمت الاستعادة. سيُعاد تشغيل البرنامج الآن.", Title, MessageType.Success);
                try
                {
                    var exe = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exe)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true });
                }
                catch { /* إن تعذر الفتح التلقائي يفتحه المستخدم يدوياً */ }
                System.Windows.Application.Current.Shutdown();
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذرت الاستعادة.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
