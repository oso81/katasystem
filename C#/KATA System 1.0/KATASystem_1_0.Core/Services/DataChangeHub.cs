namespace KATASystem_1_0.Core.Services
{
    // نقطة واحدة تُعلن أن بيانات تغيّرت في قاعدة البيانات (حفظ/اعتماد/حذف).
    // تُستدعى من خدمة التدقيق التي تمرّ بها كل عملية تعديل، فلا تحتاج كل شاشة إلى كود خاص بها.
    public static class DataChangeHub
    {
        public static event Action<string?>? Changed;
        public static void Publish(string? entity)
        {
            try { Changed?.Invoke(entity); } catch { /* الإعلان لا يجوز أن يُفشل عملية الحفظ */ }
        }
    }
}
