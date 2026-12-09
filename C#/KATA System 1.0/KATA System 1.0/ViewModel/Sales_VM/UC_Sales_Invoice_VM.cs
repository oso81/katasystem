using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    public class UC_Sales_Invoice_VM : SalesInvoiceVMBase
    {
        public UC_Sales_Invoice_VM(ISalesService svc, IMessageService msg, IPartyLedgerService ledger)
            : base(svc, msg, ledger, SalesInvoiceType.Normal) { }
        protected override string ScreenTitle => "فاتورة مبيعات";
    }
}
