using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    /// <summary>نموذج بطاقة العميل (الشاشة تربط به عبر SelectedCustomer.* بأسمائها القديمة)</summary>
    public partial class CustomerForm : ObservableObject
    {
        [ObservableProperty] private int _customer_ID;
        [ObservableProperty] private string _customer_Name = string.Empty;
        [ObservableProperty] private string _phone = string.Empty;
        [ObservableProperty] private string _mobile = string.Empty;
        [ObservableProperty] private string _address = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private decimal _creditLimit;
        [ObservableProperty] private AccountOption? _account;
    }

    /// <summary>بطاقة العميل: إضافة وتعديل مع ربط/إنشاء الحساب المحاسبي</summary>
    public partial class UC_Add_Customer_VM : ObservableObject, ICardHost
    {
        private readonly ICustomerService _customers;
        private readonly IMessageService _msg;

        public UC_Add_Customer_VM(ICustomerService customers, IMessageService msg)
        {
            _customers = customers; _msg = msg;
            AddCustomerCommand = new AsyncRelayCommand(SaveAsync);
            _ = InitAsync(null);
        }

        public Action? CloseRequested { get; set; }

        public IAsyncRelayCommand AddCustomerCommand { get; }

        [ObservableProperty] private CustomerForm _selectedCustomer = new();
        [ObservableProperty] private string _saveButtonText = "+ إضافة العميل";
        public ObservableCollection<AccountOption> Accounts { get; } = new();

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "بطاقة العميل", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync(int? editId)
        {
            try
            {
                var accs = await _customers.GetLinkableAccountsAsync();
                Accounts.Clear();
                foreach (var a in accs) Accounts.Add(new AccountOption { Id = a.Id, AccountNumber = a.AccountNumber, Name = a.Name });
                if (editId != null) await LoadForEditAsync(editId.Value);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>يفتح البطاقة على عميل موجود للتعديل (من شاشة إدارة العملاء)</summary>
        public async Task LoadForEditAsync(int id)
        {
            try
            {
                var c = await _customers.GetAsync(id);
                if (c == null) { _msg.Show("العميل غير موجود.", "بطاقة العميل", MessageType.Warning); return; }
                SelectedCustomer = new CustomerForm
                {
                    Customer_ID = c.Id,
                    Customer_Name = c.Name,
                    Phone = c.Phone,
                    Mobile = c.Mobile ?? string.Empty,
                    Address = c.Address,
                    Notes = c.Notes ?? string.Empty,
                    CreditLimit = c.CreditLimit,
                    Account = Accounts.FirstOrDefault(a => a.Id == c.AccountId)
                };
                SaveButtonText = "حفظ التعديلات";
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveAsync()
        {
            try
            {
                var f = SelectedCustomer;
                var result = await _customers.SaveAsync(new Customer
                {
                    Id = f.Customer_ID,
                    Name = f.Customer_Name,
                    Phone = f.Phone,
                    Mobile = f.Mobile,
                    Address = f.Address,
                    Notes = f.Notes,
                    CreditLimit = f.CreditLimit,
                    AccountId = f.Account?.Id,
                    IsActive = true
                });

                var done = f.Customer_ID == 0 ? $"تمت إضافة العميل برقم {result.Id}." : "تم حفظ تعديلات العميل.";
                if (result.AccountNumber != null) done += $"\nالحساب المرتبط: {result.AccountNumber}";
                _msg.Show(done, "بطاقة العميل", MessageType.Information);
                if (result.Warning != null) _msg.Show(result.Warning, "تنبيه الحساب المرتبط", MessageType.Warning);

                if (f.Customer_ID != 0 && CloseRequested != null) { CloseRequested(); return; }
                SelectedCustomer = new CustomerForm();
                SaveButtonText = "+ إضافة العميل";
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
