using System.Runtime.InteropServices;
using System.Windows;

namespace KATASystem_1_0
{
    public partial class App : Application
    {
        [DllImport("shell32.dll", SetLastError = true)]
        private static extern void SetCurrentProcessExplicitAppUserModelID(
            [MarshalAs(UnmanagedType.LPWStr)] string AppID);

        protected override void OnStartup(StartupEventArgs e)
        {
            SetCurrentProcessExplicitAppUserModelID("KATA.ERP.System.1.0");
            base.OnStartup(e);
        }
    }
}