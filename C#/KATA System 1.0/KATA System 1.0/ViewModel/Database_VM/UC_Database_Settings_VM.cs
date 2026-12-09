using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Database_VM
{
    /// <summary>إعدادات الاتصال بقاعدة البيانات: تعديل واختبار وحفظ معلمات الاتصال في ملف الإعدادات المحلي المشفّر.</summary>
    public partial class UC_Database_Settings_VM : ObservableObject
    {
        private const string Title = "الاتصال بقاعدة البيانات";
        private readonly IDatabaseService _svc;
        private readonly IMessageService _msg;

        public UC_Database_Settings_VM(IDatabaseService svc, IMessageService msg)
        {
            _svc = svc;
            _msg = msg;
            TestConnectionCommand = new AsyncRelayCommand(TestAsync);
            SaveConnectionCommand = new AsyncRelayCommand(SaveAsync);
            _ = LoadAsync();
        }

        public IAsyncRelayCommand TestConnectionCommand { get; }
        public IAsyncRelayCommand SaveConnectionCommand { get; }

        [ObservableProperty] private string _serverName = string.Empty;
        [ObservableProperty] private string _databaseName = string.Empty;
        [ObservableProperty] private bool _isWindowsAuth = true;
        [ObservableProperty] private bool _isSqlAuth;
        [ObservableProperty] private string _sqlUsername = string.Empty;
        [ObservableProperty] private string _sqlPassword = string.Empty;
        [ObservableProperty] private bool _isConnected;
        [ObservableProperty] private string _connectionStatus = "جارٍ الفحص...";
        [ObservableProperty] private string _databaseSize = "-";
        [ObservableProperty] private string _serverVersion = "-";

        private int _connectTimeoutSeconds = 30;
        private bool _encrypt = true;
        private bool _trustServerCertificate = true;
        private bool _autoReconnect = true;

        private ConnectionSettingsDto BuildDto() => new()
        {
            ServerName = ServerName,
            DatabaseName = DatabaseName,
            WindowsAuth = IsWindowsAuth,
            UserName = SqlUsername,
            Password = SqlPassword,
            ConnectTimeoutSeconds = _connectTimeoutSeconds,
            Encrypt = _encrypt,
            TrustServerCertificate = _trustServerCertificate,
            AutoReconnect = _autoReconnect
        };

        private void ApplyInfo(DatabaseInfo i)
        {
            IsConnected = i.Connected;
            ConnectionStatus = i.Connected ? "متصل" : "غير متصل";
            DatabaseSize = i.Connected ? i.SizeText : "-";
            ServerVersion = i.Connected ? i.Version : "-";
        }

        private async Task LoadAsync()
        {
            try
            {
                var i = await _svc.GetInfoAsync();
                ServerName = i.ServerName;
                DatabaseName = i.DatabaseName;
                IsWindowsAuth = i.WindowsAuth;
                IsSqlAuth = !i.WindowsAuth;
                SqlUsername = i.UserName;
                _connectTimeoutSeconds = i.ConnectTimeoutSeconds;
                _encrypt = i.Encrypt;
                _trustServerCertificate = i.TrustServerCertificate;
                _autoReconnect = i.AutoReconnect;
                ApplyInfo(i);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر قراءة حالة الاتصال.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task TestAsync()
        {
            try
            {
                ConnectionStatus = "جارٍ اختبار الاتصال...";
                var i = await _svc.TestConnectionAsync(BuildDto());
                ApplyInfo(i);
                _msg.Show(i.Connected ? "تم الاتصال بالخادم بنجاح." : "فشل الاتصال: " + i.Error, Title, i.Connected ? MessageType.Success : MessageType.Warning);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر اختبار الاتصال.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task SaveAsync()
        {
            try
            {
                await _svc.SaveConnectionAsync(BuildDto());
                await LoadAsync();
                _msg.Show("تم اختبار وحفظ إعدادات الاتصال بنجاح. ستُستخدم الإعدادات الجديدة تلقائياً للعمليات القادمة.", Title, MessageType.Success);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر حفظ إعدادات الاتصال.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
