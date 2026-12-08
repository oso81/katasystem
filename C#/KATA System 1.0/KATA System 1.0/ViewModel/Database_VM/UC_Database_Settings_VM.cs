using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Database_VM
{
    /// <summary>الاتصال بقاعدة البيانات: عرض معلمات الاتصال الحالي (ثابتة في البرنامج) واختبار الاتصال وحالة القاعدة.</summary>
    public partial class UC_Database_Settings_VM : ObservableObject
    {
        private const string Title = "الاتصال بقاعدة البيانات";
        private readonly IDatabaseService _svc;
        private readonly IMessageService _msg;

        public UC_Database_Settings_VM(IDatabaseService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            TestConnectionCommand = new AsyncRelayCommand(async () => { await LoadAsync(); _msg.Show(IsConnected ? "الاتصال ناجح." : "فشل الاتصال: " + _error, Title, IsConnected ? MessageType.Success : MessageType.Warning); });
            SaveConnectionCommand = new RelayCommand(() => { });
            _ = LoadAsync();
        }

        private string _error = string.Empty;
        public IAsyncRelayCommand TestConnectionCommand { get; }
        public IRelayCommand SaveConnectionCommand { get; }

        [ObservableProperty] private string _serverName = string.Empty;
        [ObservableProperty] private string _databaseName = string.Empty;
        [ObservableProperty] private bool _isWindowsAuth;
        [ObservableProperty] private bool _isSqlAuth;
        [ObservableProperty] private string _sqlUsername = string.Empty;
        [ObservableProperty] private string _sqlPassword = string.Empty;
        [ObservableProperty] private bool _isConnected;
        [ObservableProperty] private string _connectionStatus = "جارٍ الفحص...";
        [ObservableProperty] private string _databaseSize = "-";
        [ObservableProperty] private string _serverVersion = "-";

        private async Task LoadAsync()
        {
            try
            {
                var i = await _svc.GetInfoAsync();
                ServerName = i.ServerName; DatabaseName = i.DatabaseName; IsWindowsAuth = i.WindowsAuth; IsSqlAuth = !i.WindowsAuth; SqlUsername = i.UserName;
                IsConnected = i.Connected; _error = i.Error;
                ConnectionStatus = i.Connected ? "متصل" : "غير متصل";
                DatabaseSize = i.Connected ? i.SizeText : "-"; ServerVersion = i.Connected ? i.Version : "-";
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر قراءة حالة الاتصال.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
