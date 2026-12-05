namespace KATASystem_1_0.Coer.Models
{
    /// <summary>
    /// نموذج بيانات الرسالة ونصوصها الديناميكية
    /// </summary>
    public class MessageModel
    {
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? Details { get; set; }

        public MessageType Type { get; set; } = MessageType.Information;
        public MessageBoxButtons Buttons { get; set; } = MessageBoxButtons.OK;

        // نصوص الأزرار الديناميكية (قابلة للتخصيص عند كل استدعاء)
        public string OkButtonText { get; set; } = "موافق";
        public string CancelButtonText { get; set; } = "إلغاء";
        public string YesButtonText { get; set; } = "نعم";
        public string NoButtonText { get; set; } = "لا";
        public string RetryButtonText { get; set; } = "إعادة المحاولة";
        public string AbortButtonText { get; set; } = "إحباط";
        public string IgnoreButtonText { get; set; } = "تجاهل";
        public string CloseButtonToolTip { get; set; } = "إغلاق";
    }
}