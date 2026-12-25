using System;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DropFetch.Core;
using DropFetch.UI;

#if !NET
[assembly: System.Reflection.AssemblyVersion(AppMeta.Version)]
[assembly: System.Reflection.AssemblyFileVersion(AppMeta.Version)]
[assembly: System.Reflection.AssemblyInformationalVersion(AppMeta.Version)]
#endif

namespace DropFetch
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            EnableDpiAwarenessSafely();
            ConfigureSecurityProtocolSafely();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnApplicationThreadException;

            Application.Run(new MainForm());
        }

        private static void EnableDpiAwarenessSafely()
        {
            try
            {
                SetProcessDPIAware();
            }
            catch (Exception)
            {
            }
        }

        private static void ConfigureSecurityProtocolSafely()
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768;
            }
            catch (Exception)
            {
            }
        }

        private static void OnApplicationThreadException(object sender, ThreadExceptionEventArgs e)
        {
            string message = e != null && e.Exception != null
                ? e.Exception.Message
                : "An unexpected application error occurred.";

            MessageBox.Show(
                string.Format("Unexpected error:\r\n\r\n{0}", message),
                AppMeta.Name,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
