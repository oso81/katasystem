namespace KATASystem_1_0.Core.Models
{
    /// <summary>
    /// أنواع الرسائل المدعومة في النظام
    /// </summary>
    public enum MessageType
    {
        Information,
        Warning,
        Error,
        Question,
        Success
    }

    /// <summary>
    /// مجموعات الأزرار القياسية المحاكية لـ MessageBoxButtons
    /// </summary>
    public enum MessageBoxButtons
    {
        OK,
        OKCancel,
        YesNo,
        YesNoCancel,
        RetryCancel,
        AbortRetryIgnore
    }

    /// <summary>
    /// النتيجة المرجعة بناءً على قرار المستخدم
    /// </summary>
    public enum DialogResult
    {
        None = 0,
        OK = 1,
        Cancel = 2,
        Abort = 3,
        Retry = 4,
        Ignore = 5,
        Yes = 6,
        No = 7
    }
}