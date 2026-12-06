using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    /// <summary>البيع السريع: نفس الفاتورة، العميل اختياري (نقداً) ورقم المستند من نفس تسلسل فواتير المبيعات</summary>
    public class UC_Quick_Sale_VM : SalesInvoiceVMBase
    {
        public UC_Quick_Sale_VM(ISalesService svc, IMessageService msg) : base(svc, msg, SalesInvoiceType.Quick) { }
        protected override string ScreenTitle => "بيع سريع";
    }
}
