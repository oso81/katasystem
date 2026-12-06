namespace KATASystem_1_0.Core.Models
{
    /// <summary>طرق الدفع: نقدي وآجل وتحويل فقط. القيمة 3 كانت للشيك وأُلغيت، لا تُعاد استخدامها حتى لا تتغير القيم المخزنة.</summary>
    public enum PaymentMethod { Cash = 1, Credit = 2, Transfer = 4 }
    // القيمة 2 (شيك) ملغاة ولا تُعاد استخدامها حتى لا تتغير أرقام البيانات القديمة
    public enum VoucherPaymentMethod { Cash = 1, Transfer = 3 }
    public enum DocumentStatus { Draft = 0, Approved = 1, Posted = 2, Cancelled = 3 }
    public enum VoucherType { Receipt = 1, Payment = 2 }
    public enum BeneficiaryType { Customer = 1, Supplier = 2, Account = 3, Other = 4 }
    public enum SalesInvoiceType { Normal = 1, Quick = 2 }
    public enum AccountType { Main = 1, Sub = 2 }
    public enum AccountCategory { Assets = 1, Liabilities = 2, Equity = 3, Revenue = 4, Expenses = 5 }
    public enum FinalReportType { BalanceSheet = 1, IncomeStatement = 2, TradingAccount = 3 }
    public enum AccountNature { Debit = 1, Credit = 2 }
    public enum StockMovementType { PurchaseIn = 1, PurchaseReturnOut = 2, SaleOut = 3, SaleReturnIn = 4, TransferOut = 5, TransferIn = 6, CountAdjustment = 7, Opening = 8 }
    public enum DocumentType
    {
        Manual = 0, PurchaseInvoice = 1, PurchaseReturn = 2, SalesInvoice = 3, SalesReturn = 4,
        ReceiptVoucher = 5, PaymentVoucher = 6, StockTransfer = 7, InventoryCount = 8, JournalEntry = 9
    }
    public enum AuditAction { Create = 1, Update = 2, Delete = 3, Post = 4, Print = 5, Login = 6, Logout = 7, Backup = 8, Restore = 9, LoginFailed = 10 }
    public enum BackupType { Manual = 1, Scheduled = 2, Restore = 3 }
    public enum BackupStatus { Success = 1, Failed = 2 }
}
