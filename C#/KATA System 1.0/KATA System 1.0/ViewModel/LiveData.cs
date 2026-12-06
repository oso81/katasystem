using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.ViewModel
{
    // رسالة تصل كل الشاشات المفتوحة بعد أي حفظ أو اعتماد أو حذف (مرة واحدة بعد هدوء قصير)
    public sealed class DataChangedMessage { }

    public static class LiveData
    {
        private static readonly object Gate = new();
        private static bool _started;
        private static System.Threading.Timer? _timer;     // مؤقت واحد طوال عمر التطبيق، يُعاد ضبطه بدل إنشاء جديد

        private static void EnsureStarted()
        {
            lock (Gate)
            {
                if (_started) return;
                _started = true;
                _timer = new System.Threading.Timer(_ =>
                {
                    var app = Application.Current;
                    if (app == null) return;
                    app.Dispatcher.BeginInvoke(new Action(() => WeakReferenceMessenger.Default.Send(new DataChangedMessage())));
                }, null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
                DataChangeHub.Changed += _ =>
                {
                    // تجميع الإعلانات المتتالية: كل إعلان يعيد ضبط المؤقت. الإعلان الأهم يأتي بعد الـ Commit مباشرة.
                    lock (Gate) { _timer?.Change(300, System.Threading.Timeout.Infinite); }
                };
            }
        }

        // تسجيل ضعيف: لا يمنع إغلاق الشاشة من تحرير الذاكرة. المعالج يجب أن يكون static lambda.
        public static void Register<T>(T vm, Action<T> onChanged) where T : class
        {
            EnsureStarted();
            WeakReferenceMessenger.Default.Register<T, DataChangedMessage>(vm, (r, _) => onChanged(r));
        }

        // دمج قائمة جديدة في مجموعة مربوطة بواجهة دون كسر العنصر المحدد حالياً
        public static void Merge<T>(ObservableCollection<T> col, IList<T> fresh, Func<T, int> key, int? selectedKey) where T : class
        {
            for (int i = 0; i < fresh.Count; i++)
            {
                var f = fresh[i];
                var k = key(f);
                var idx = -1;
                for (int j = i; j < col.Count; j++) if (key(col[j]) == k) { idx = j; break; }
                if (idx < 0) col.Insert(i, f);
                else
                {
                    if (idx != i) col.Move(idx, i);
                    if (selectedKey != k) col[i] = f;      // العنصر المحدد يبقى كما هو حتى لا تُمسح اختيارات المستخدم
                }
            }
            for (int i = col.Count - 1; i >= fresh.Count; i--)
                if (selectedKey == null || key(col[i]) != selectedKey) col.RemoveAt(i);
        }
    }
}
