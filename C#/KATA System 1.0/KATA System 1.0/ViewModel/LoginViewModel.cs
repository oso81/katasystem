using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.ViewModel
{
    public partial class LoginViewModel : ObservableObject
    {
        private readonly IAuthService _auth;

        public LoginViewModel(IAuthService auth)
        {
            _auth = auth;
            LoginCommand = new AsyncRelayCommand<PasswordBox>(LoginAsync);
            MinimizeCommand = new RelayCommand(() => { if (Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) is { } w) w.WindowState = WindowState.Minimized; });
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
        }

        /// <summary>نجح الدخول (المعامل: هل يجب تغيير كلمة المرور؟)</summary>
        public event Action<LoginResult>? LoginSucceeded;
        public event Action? CloseRequested;

        [ObservableProperty] private string _username = string.Empty;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasError))] private string _errorMessage = string.Empty;
        [ObservableProperty] private bool _isBusy;
        public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

        public IAsyncRelayCommand<PasswordBox> LoginCommand { get; }
        public IRelayCommand MinimizeCommand { get; }
        public IRelayCommand CloseCommand { get; }

        private async Task LoginAsync(PasswordBox? box)
        {
            if (IsBusy) return;
            ErrorMessage = string.Empty;
            try
            {
                IsBusy = true;
                var result = await _auth.LoginAsync(Username, box?.Password ?? string.Empty);
                if (result.Success) { LoginSucceeded?.Invoke(result); return; }
                ErrorMessage = result.Error ?? "تعذر تسجيل الدخول.";
                box?.Clear();
            }
            catch (Exception ex)
            {
                // غالباً القاعدة غير متصلة أو الترحيلات غير مطبقة
                ErrorMessage = "تعذر الاتصال بقاعدة البيانات. تأكد أن SQL Server يعمل وأنك طبّقت Update-Database. (" + ex.GetBaseException().Message + ")";
            }
            finally { IsBusy = false; }
        }
    }
}
