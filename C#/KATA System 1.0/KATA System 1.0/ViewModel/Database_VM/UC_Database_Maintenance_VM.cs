using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Database_VM
{
    /// <summary>إعدادات الاتصال والأداء وصيانة القاعدة: مهلة الاتصال، التشفير، الشهادة، إعادة المحاولة، فحص السلامة، إعادة بناء الفهارس، تقليص السجل.</summary>
    public partial class UC_Database_Maintenance_VM : ObservableObject
    {
        private const string Title = "صيانة قاعدة البيانات";
        private readonly IDatabaseService _svc;
        private readonly IMessageService _msg;

        public UC_Database_Maintenance_VM(IDatabaseService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            CheckDbIntegrityCommand = new AsyncRelayCommand(async () =>
            {
                if (!Confirm("فحص السلامة قد يستغرق وقتاً ويبطئ النظام. متابعة؟")) return;
                await Run(async () =>
                {
                    var r = await _svc.CheckIntegrityAsync();
                    _msg.Show(r.Count == 0 ? "القاعدة سليمة، لا توجد أخطاء." : "وُجدت مشاكل في القاعدة، خذ نسخة احتياطية الآن وراجع المختص:\n" + string.Join("\n", r.Take(10)), Title, r.Count == 0 ? MessageType.Success : MessageType.Warning);
                });
            });
            RebuildIndexesCommand = new AsyncRelayCommand(async () =>
            {
                if (!Confirm("إعادة بناء الفهارس تقفل الجداول لحظياً وتبطئ النظام أثناء التنفيذ. نفّذها خارج أوقات العمل. متابعة؟")) return;
                await Run(async () => { var n = await _svc.RebuildIndexesAsync(); _msg.Show($"تمت إعادة بناء فهارس {n} جدولاً.", Title, MessageType.Success); });
            });
            ShrinkLogCommand = new AsyncRelayCommand(async () =>
            {
                if (!Confirm("سيُقلَّص ملف السجل (log). يُنصح بأخذ نسخة احتياطية قبلها. متابعة؟")) return;
                await Run(async () => { var m = await _svc.ShrinkLogAsync(); _msg.Show(m, Title, MessageType.Success); });
            });
            SaveDbSettingsCommand = new AsyncRelayCommand(SaveSettingsAsync);
            _ = LoadAsync();
        }

        public IAsyncRelayCommand CheckDbIntegrityCommand { get; }
        public IAsyncRelayCommand RebuildIndexesCommand { get; }
        public IAsyncRelayCommand ShrinkLogCommand { get; }
        public IAsyncRelayCommand SaveDbSettingsCommand { get; }

        [ObservableProperty] private int _connectionTimeoutSeconds = 30;
        [ObservableProperty] private bool _encryptConnection = true;
        [ObservableProperty] private bool _trustServerCertificate = true;
        [ObservableProperty] private bool _autoReconnect = true;
        [ObservableProperty] private string _lastSuccessfulBackupDate = "-";
        [ObservableProperty] private string _lastMaintenanceDate = "-";

        private bool Confirm(string text) => _msg.Show(text, "تأكيد", MessageType.Question, MessageBoxButtons.YesNo) == DialogResult.Yes;

        private async Task Run(Func<Task> work)
        {
            try { await work(); await LoadAsync(); }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تنفيذ العملية.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task SaveSettingsAsync()
        {
            await Run(async () =>
            {
                await _svc.SaveAdvancedSettingsAsync(ConnectionTimeoutSeconds, EncryptConnection, TrustServerCertificate, AutoReconnect);
                _msg.Show("تم اختبار وحفظ إعدادات الاتصال والأداء بنجاح.", Title, MessageType.Success);
            });
        }

        private async Task LoadAsync()
        {
            try
            {
                var i = await _svc.GetInfoAsync();
                ConnectionTimeoutSeconds = i.ConnectTimeoutSeconds;
                EncryptConnection = i.Encrypt;
                TrustServerCertificate = i.TrustServerCertificate;
                AutoReconnect = i.AutoReconnect;
                LastSuccessfulBackupDate = i.LastBackup?.ToString("yyyy/MM/dd HH:mm") ?? "لا توجد";
                LastMaintenanceDate = i.LastMaintenance?.ToString("yyyy/MM/dd HH:mm") ?? "لم تُنفَّذ";
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch { /* الملخص اختياري */ }
        }
    }
}
