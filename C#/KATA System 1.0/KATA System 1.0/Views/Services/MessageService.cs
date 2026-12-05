using KATASystem_1_0.Coer.Models;
using KATASystem_1_0.ViewModel;
using KATASystem_1_0.Views.Dialogs;
using System;
using System.Linq;
using System.Threading;
using System.Windows;

namespace KATASystem_1_0.Views.Services
{
    public class MessageService : IMessageService
    {
        // قفل لمنع تداخل أكثر من رسالة متزامنة بصورة غير منظمة
        private static readonly SemaphoreSlim _dialogLock = new(1, 1);

        public DialogResult Show(
            string message,
            string title,
            MessageType type = MessageType.Information,
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            string? details = null)
        {
            var model = new MessageModel
            {
                Message = message,
                Title = title,
                Type = type,
                Buttons = buttons,
                Details = details
            };

            return Show(model);
        }

        public DialogResult Show(MessageModel model)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));

            var app = Application.Current;
            if (app?.Dispatcher == null)
                return DialogResult.None;

            // إذا تم الاستدعاء من Thread خلفي، يتم تمريره بأمان إلى UI Dispatcher وانتظار النتيجة
            if (!app.Dispatcher.CheckAccess())
            {
                return app.Dispatcher.Invoke(() => Show(model));
            }

            // ضمان عرض الرسائل بالتسلسل المنظم دون تراكب عشوائي
            bool lockAcquired = _dialogLock.Wait(0);
            if (!lockAcquired)
            {
                while (!_dialogLock.Wait(15))
                {
                    app.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                }
            }

            try
            {
                var viewModel = new MessageWindowViewModel(model);
                var window = new MessageWindow(viewModel);

                Window? owner = ResolveActiveOwner(app);
                if (owner != null && !ReferenceEquals(owner, window))
                {
                    window.Owner = owner;
                    window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
                else
                {
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                }

                window.ShowDialog();
                return viewModel.Result;
            }
            finally
            {
                _dialogLock.Release();
            }
        }

        private static Window? ResolveActiveOwner(Application app)
        {
            // البحث عن النافذة النشطة حالياً (يدعم MainWindow وأي نافذة فرعية مفتوحة)
            var activeWindow = app.Windows
                .OfType<Window>()
                .FirstOrDefault(w => w.IsActive && w.IsVisible && w.WindowState != WindowState.Minimized);

            if (activeWindow != null)
                return activeWindow;

            var visibleWindow = app.Windows
                .OfType<Window>()
                .LastOrDefault(w => w.IsVisible && w.WindowState != WindowState.Minimized);

            return visibleWindow ?? app.MainWindow;
        }
    }
}