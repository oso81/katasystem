using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    public class UserRow
    {
        public UserListItem Item { get; }
        public int RowNumber { get; set; }
        public UserRow(UserListItem item) => Item = item;
        public int Id => Item.Id;
        public string Username => Item.UserName;
        public string FullName => Item.FullName;
        public string RoleName => Item.RoleName;
        public string? Phone => Item.Phone;
        public DateTime? LastLoginAt => Item.LastLoginAt;
        public string Status => Item.IsActive ? "نشط" : "موقّف";
    }

    public partial class PermissionRowVM : ObservableObject
    {
        public string ScreenKey { get; init; } = string.Empty;
        public int RowNumber { get; set; }
        public string ModuleName => ScreenCatalog.ModuleOf(ScreenKey);
        public string ScreenName => ScreenCatalog.ScreenOf(ScreenKey);
        [ObservableProperty] private bool _canView;
        [ObservableProperty] private bool _canAdd;
        [ObservableProperty] private bool _canEdit;
        [ObservableProperty] private bool _canDelete;
        [ObservableProperty] private bool _canPrint;
        [ObservableProperty] private bool _canPost;
        [ObservableProperty] private bool _canViewCost;

        partial void OnCanViewChanged(bool value)
        {
            if (!value) { CanAdd = CanEdit = CanDelete = CanPrint = CanPost = CanViewCost = false; }
        }
        // تفعيل أي إجراء يفعّل "عرض" تلقائياً
        partial void OnCanAddChanged(bool value) { if (value) CanView = true; }
        partial void OnCanEditChanged(bool value) { if (value) CanView = true; }
        partial void OnCanDeleteChanged(bool value) { if (value) CanView = true; }
        partial void OnCanPrintChanged(bool value) { if (value) CanView = true; }
        partial void OnCanPostChanged(bool value) { if (value) CanView = true; }
        partial void OnCanViewCostChanged(bool value) { if (value) CanView = true; }

        public PermissionRow ToDto() => new()
        {
            ScreenKey = ScreenKey, CanView = CanView, CanAdd = CanAdd, CanEdit = CanEdit, CanDelete = CanDelete,
            CanPrint = CanPrint, CanPost = CanPost, CanViewCost = CanViewCost
        };
    }

    public partial class UC_Users_Permissions_VM : ObservableObject
    {
        private readonly IUserService _users;
        private readonly IAuthService _auth;
        private readonly ICurrentUser _current;
        private readonly IMessageService _msg;
        private bool _loadingPermissions;

        /// <summary>يُطلق بعد الحفظ حتى تفرّغ الواجهة حقول كلمات المرور (PasswordBox لا يدعم الربط)</summary>
        public event Action? PasswordsCleared;

        public UC_Users_Permissions_VM(IUserService users, IAuthService auth, ICurrentUser current, IMessageService msg)
        {
            _users = users; _auth = auth; _current = current; _msg = msg;
            SaveUserCommand = new AsyncRelayCommand(SaveUserAsync);
            ClearUserFormCommand = new RelayCommand(ClearUserForm);
            AddRoleCommand = new AsyncRelayCommand(AddRoleAsync);
            SavePermissionsCommand = new AsyncRelayCommand(SavePermissionsAsync);
            SelectAllPermissionsCommand = new RelayCommand(() => SetAll(true));
            ClearAllPermissionsCommand = new RelayCommand(() => SetAll(false));
            ChangePasswordCommand = new AsyncRelayCommand(ChangePasswordAsync);
            SaveSecuritySettingsCommand = new AsyncRelayCommand(SaveSecurityAsync);
            _ = LoadAsync();
        }

        public ObservableCollection<UserRow> Users { get; } = new();
        public ObservableCollection<Role> Roles { get; } = new();
        public ObservableCollection<PermissionRowVM> RolePermissions { get; } = new();

        // ===== نموذج المستخدم =====
        [ObservableProperty] private UserRow? _selectedUser;
        [ObservableProperty] private string _username = string.Empty;
        [ObservableProperty] private string _fullName = string.Empty;
        [ObservableProperty] private Role? _selectedRole;
        [ObservableProperty] private string? _userPhone;
        [ObservableProperty] private bool _isUserActive = true;
        [ObservableProperty] private bool _mustChangePassword;
        // كلمات المرور تُملأ من الواجهة (حدث PasswordChanged)
        public string NewUserPassword { get; set; } = string.Empty;
        public string ConfirmUserPassword { get; set; } = string.Empty;
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmNewPassword { get; set; } = string.Empty;

        // ===== الصلاحيات =====
        [ObservableProperty] private Role? _selectedPermissionRole;
        // ===== كلمات المرور =====
        [ObservableProperty] private UserRow? _selectedPasswordUser;

        // ===== الأمان =====
        [ObservableProperty] private int _minPasswordLength = 6;
        [ObservableProperty] private bool _requireAlphanumericPassword;
        [ObservableProperty] private bool _requirePeriodicPasswordChange;
        [ObservableProperty] private bool _enableAccountLockout = true;
        [ObservableProperty] private int _maxFailedLoginAttempts = 5;
        [ObservableProperty] private int _lockoutMinutes = 15;
        [ObservableProperty] private bool _enableAutoLogout;
        [ObservableProperty] private int _idleLogoutMinutes = 30;
        [ObservableProperty] private bool _preventConcurrentSessions;

        [ObservableProperty] private int _selectedTabIndex;

        public IAsyncRelayCommand SaveUserCommand { get; }
        public IRelayCommand ClearUserFormCommand { get; }
        public IAsyncRelayCommand AddRoleCommand { get; }
        public IAsyncRelayCommand SavePermissionsCommand { get; }
        public IRelayCommand SelectAllPermissionsCommand { get; }
        public IRelayCommand ClearAllPermissionsCommand { get; }
        public IAsyncRelayCommand ChangePasswordCommand { get; }
        public IAsyncRelayCommand SaveSecuritySettingsCommand { get; }

        partial void OnSelectedUserChanged(UserRow? value)
        {
            if (value == null) return;
            Username = value.Username; FullName = value.FullName; UserPhone = value.Phone;
            IsUserActive = value.Item.IsActive; MustChangePassword = value.Item.MustChangePassword;
            SelectedRole = Roles.FirstOrDefault(r => r.Id == value.Item.RoleId);
        }

        partial void OnSelectedPermissionRoleChanged(Role? value) => _ = LoadPermissionsAsync();

        private async Task LoadAsync()
        {
            try
            {
                var roles = await _users.GetRolesAsync();
                Roles.Clear(); foreach (var r in roles) Roles.Add(r);
                await ReloadUsersAsync();
                SelectedPermissionRole = Roles.FirstOrDefault();
                var p = await _auth.GetPolicyAsync();
                MinPasswordLength = p.MinPasswordLength; RequireAlphanumericPassword = p.RequireAlphanumeric;
                RequirePeriodicPasswordChange = p.RequirePeriodicChange; EnableAccountLockout = p.EnableLockout;
                MaxFailedLoginAttempts = p.MaxFailedAttempts; LockoutMinutes = p.LockoutMinutes;
                EnableAutoLogout = p.EnableAutoLogout; IdleLogoutMinutes = p.IdleLogoutMinutes;
                PreventConcurrentSessions = p.PreventConcurrentSessions;
            }
            catch (ValidationException vex) { _msg.Show(vex.Message, "المستخدمون والصلاحيات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل البيانات. تأكد من تطبيق الترحيلات (Update-Database).", "المستخدمون والصلاحيات", MessageType.Error, details: ex.Message); }
        }

        private async Task ReloadUsersAsync()
        {
            var list = await _users.GetUsersAsync();
            Users.Clear();
            var n = 1;
            foreach (var u in list) Users.Add(new UserRow(u) { RowNumber = n++ });
        }

        private async Task LoadPermissionsAsync()
        {
            var role = SelectedPermissionRole;
            _loadingPermissions = true;
            try
            {
                RolePermissions.Clear();
                if (role == null) return;
                var rows = await _users.GetPermissionsAsync(role.Id);
                var n = 1;
                foreach (var r in rows)
                    RolePermissions.Add(new PermissionRowVM
                    {
                        ScreenKey = r.ScreenKey, RowNumber = n++, CanView = r.CanView, CanAdd = r.CanAdd, CanEdit = r.CanEdit,
                        CanDelete = r.CanDelete, CanPrint = r.CanPrint, CanPost = r.CanPost, CanViewCost = r.CanViewCost
                    });
            }
            catch (Exception ex) { Fail(ex); }
            finally { _loadingPermissions = false; }
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "المستخدمون والصلاحيات", MessageType.Error, details: ex.Message);
        }

        private void ClearUserForm()
        {
            SelectedUser = null;
            Username = FullName = string.Empty; UserPhone = null; SelectedRole = null;
            IsUserActive = true; MustChangePassword = false;
            ClearPasswords();
        }

        private void ClearPasswords()
        {
            NewUserPassword = ConfirmUserPassword = CurrentPassword = NewPassword = ConfirmNewPassword = string.Empty;
            PasswordsCleared?.Invoke();
        }

        private async Task SaveUserAsync()
        {
            try
            {
                var isNew = SelectedUser == null;
                if (isNew && NewUserPassword != ConfirmUserPassword) throw new ValidationException("كلمة المرور وتأكيدها غير متطابقتين.");
                var dto = new UserListItem
                {
                    Id = SelectedUser?.Id ?? 0, UserName = Username, FullName = FullName, RoleId = SelectedRole?.Id,
                    Phone = UserPhone, IsActive = IsUserActive, MustChangePassword = MustChangePassword
                };
                await _users.SaveUserAsync(dto, isNew ? NewUserPassword : null);
                await ReloadUsersAsync();
                ClearUserForm();
                _msg.Show("تم حفظ المستخدم.", "المستخدمون", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task AddRoleAsync()
        {
            try
            {
                var name = KATASystem_1_0.Views.Dialogs.InputDialog.Ask("دور جديد", "اسم الدور الجديد:");
                if (string.IsNullOrWhiteSpace(name)) return;
                var id = await _users.AddRoleAsync(name, null);
                Roles.Clear(); foreach (var r in await _users.GetRolesAsync()) Roles.Add(r);
                SelectedPermissionRole = Roles.FirstOrDefault(r => r.Id == id);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void SetAll(bool value)
        {
            foreach (var r in RolePermissions)
            {
                if (value) { r.CanView = r.CanAdd = r.CanEdit = r.CanDelete = r.CanPrint = r.CanPost = r.CanViewCost = true; }
                else r.CanView = false;
            }
        }

        private async Task SavePermissionsAsync()
        {
            try
            {
                if (SelectedPermissionRole == null) throw new ValidationException("اختر دوراً أولاً.");
                await _users.SavePermissionsAsync(SelectedPermissionRole.Id, RolePermissions.Select(r => r.ToDto()));
                _msg.Show("تم حفظ الصلاحيات. تسري على المستخدمين عند دخولهم التالي.", "الصلاحيات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); await LoadPermissionsAsync(); }
        }

        private async Task ChangePasswordAsync()
        {
            try
            {
                if (SelectedPasswordUser == null) throw new ValidationException("اختر المستخدم.");
                if (NewPassword != ConfirmNewPassword) throw new ValidationException("كلمة المرور الجديدة وتأكيدها غير متطابقتين.");
                if (SelectedPasswordUser.Id == _current.Id)
                    await _auth.ChangeOwnPasswordAsync(SelectedPasswordUser.Id, CurrentPassword, NewPassword);
                else
                    await _users.ResetPasswordAsync(SelectedPasswordUser.Id, NewPassword);
                ClearPasswords();
                _msg.Show(SelectedPasswordUser.Id == _current.Id ? "تم تغيير كلمة المرور." : "تمت إعادة تعيين كلمة المرور. سيُطلب من المستخدم تغييرها عند الدخول.",
                    "كلمات المرور", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveSecurityAsync()
        {
            try
            {
                await _auth.SavePolicyAsync(new SecurityPolicy
                {
                    MinPasswordLength = MinPasswordLength, RequireAlphanumeric = RequireAlphanumericPassword,
                    RequirePeriodicChange = RequirePeriodicPasswordChange, EnableLockout = EnableAccountLockout,
                    MaxFailedAttempts = MaxFailedLoginAttempts, LockoutMinutes = LockoutMinutes,
                    EnableAutoLogout = EnableAutoLogout, IdleLogoutMinutes = IdleLogoutMinutes,
                    PreventConcurrentSessions = PreventConcurrentSessions
                });
                _msg.Show("تم حفظ إعدادات الأمان.", "الأمان", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
