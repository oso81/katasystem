using System;

namespace KATASystem_1_0.ViewModel
{
    /// <summary>بطاقة تُفتح في نافذتها الخاصة وتستطيع طلب إغلاقها (مثلاً بعد حفظ تعديل)</summary>
    public interface ICardHost
    {
        Action? CloseRequested { get; set; }
    }
}
