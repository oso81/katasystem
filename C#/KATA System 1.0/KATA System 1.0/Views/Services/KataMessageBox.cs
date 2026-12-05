using KATASystem_1_0.Coer.Models;

namespace KATASystem_1_0.Views.Services
{
    /// <summary>
    /// نقطة الوصول المركزية لعرض الرسائل في جميع أنحاء KATA System
    /// </summary>
    public static class KataMessageBox
    {
        private static IMessageService _service = new MessageService();

        /// <summary>
        /// إمكانية استبدال الخدمة مستقبلاً (مثل اختبارات الوحدة Unit Testing)
        /// </summary>
        public static void Configure(IMessageService service)
        {
            if (service != null)
                _service = service;
        }

        public static DialogResult Show(string message, string title)
        {
            return _service.Show(message, title, MessageType.Information, MessageBoxButtons.OK);
        }

        public static DialogResult Show(
            string message,
            string title,
            MessageType type)
        {
            return _service.Show(message, title, type, MessageBoxButtons.OK);
        }

        public static DialogResult Show(
            string message,
            string title,
            MessageType type,
            MessageBoxButtons buttons,
            string? details = null)
        {
            return _service.Show(message, title, type, buttons, details);
        }

        public static DialogResult Show(MessageModel model)
        {
            return _service.Show(model);
        }
    }
}