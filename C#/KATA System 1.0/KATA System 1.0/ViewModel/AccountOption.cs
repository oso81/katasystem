using CommunityToolkit.Mvvm.ComponentModel;

namespace KATASystem_1_0.ViewModel
{
    /// <summary>خيار حساب في قوائم الربط (بطاقة مورد/عميل): رقم + اسم للعرض</summary>
    public partial class AccountOption : ObservableObject
    {
        public int Id { get; set; }
        public string AccountNumber { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Display => string.IsNullOrEmpty(AccountNumber) ? Name : $"{AccountNumber} - {Name}";
        public override string ToString() => Display;
    }
}
