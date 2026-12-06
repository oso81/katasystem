using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel
{
    /// <summary>نموذج بطاقة المورد (الشاشة تربط به عبر SelectedSuppliers.*)</summary>
    public partial class SupplierForm : ObservableObject
    {
        [ObservableProperty] private int _id;
        [ObservableProperty] private string _name = string.Empty;
        [ObservableProperty] private string _phone = string.Empty;
        [ObservableProperty] private string _mobile = string.Empty;
        [ObservableProperty] private string _address = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private decimal _creditLimit;
        [ObservableProperty] private int? _accountId;
    }

    /// <summary>بطاقة المورد: إضافة وتعديل مع ربط/إنشاء الحساب المحاسبي</summary>
    public partial class UC_ADD_Supplier_VM : ObservableObject, ICardHost
    {
        private readonly ISupplierService _suppliers;
        private readonly IMessageService _msg;

        public UC_ADD_Supplier_VM(ISupplierService suppliers, IMessageService msg)
        {
            _suppliers = suppliers; _msg = msg;
            AddSupplierCommand = new AsyncRelayCommand(SaveAsync);
            _ = InitAsync(null);
        }

        public Action? CloseRequested { get; set; }
        public IAsyncRelayCommand AddSupplierCommand { get; }

        [ObservableProperty] private SupplierForm _selectedSuppliers = new();
        [ObservableProperty] private string _saveButtonText = "+ إضافة المورد";
        public ObservableCollection<AccountOption> Accounts { get; } = new();

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "بطاقة المورد", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync(int? editId)
        {
            try
            {
                var accs = await _suppliers.GetLinkableAccountsAsync();
                Accounts.Clear();
                foreach (var a in accs) Accounts.Add(new AccountOption { Id = a.Id, AccountNumber = a.AccountNumber, Name = a.Name });
                if (editId != null) await LoadForEditAsync(editId.Value);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>يفتح البطاقة على مورد موجود للتعديل (من شاشة إدارة الموردين)</summary>
        public async Task LoadForEditAsync(int id)
        {
            try
            {
                var s = await _suppliers.GetAsync(id);
                if (s == null) { _msg.Show("المورد غير موجود.", "بطاقة المورد", MessageType.Warning); return; }
                SelectedSuppliers = new SupplierForm
                {
                    Id = s.Id,
                    Name = s.Name,
                    Phone = s.Phone,
                    Mobile = s.Mobile,
                    Address = s.Address,
                    Notes = s.Notes,
                    CreditLimit = s.CreditLimit,
                    AccountId = s.AccountId
                };
                SaveButtonText = "حفظ التعديلات";
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveAsync()
        {
            try
            {
                var f = SelectedSuppliers;
                var result = await _suppliers.SaveAsync(new Supplier
                {
                    Id = f.Id,
                    Name = f.Name,
                    Phone = f.Phone,
                    Mobile = f.Mobile,
                    Address = f.Address,
                    Notes = f.Notes,
                    CreditLimit = f.CreditLimit,
                    AccountId = f.AccountId,
                    IsActive = true
                });

                var done = f.Id == 0 ? $"تمت إضافة المورد برقم {result.Id}." : "تم حفظ تعديلات المورد.";
                if (result.AccountNumber != null) done += $"\nالحساب المرتبط: {result.AccountNumber}";
                _msg.Show(done, "بطاقة المورد", MessageType.Information);
                if (result.Warning != null) _msg.Show(result.Warning, "تنبيه الحساب المرتبط", MessageType.Warning);

                // تعديل سجل: تُغلق النافذة بعد الحفظ. إضافة: تُفرَّغ البطاقة لإدخال متتابع
                if (f.Id != 0 && CloseRequested != null) { CloseRequested(); return; }
                SelectedSuppliers = new SupplierForm();
                SaveButtonText = "+ إضافة المورد";
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
