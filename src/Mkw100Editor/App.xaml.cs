using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Mkw100Editor.Device;
using Mkw100Editor.Storage;

namespace Mkw100Editor
{
    public partial class App : Application
    {
        private Mutex singleInstance;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Two programs that write at the same time would mix their packets
            bool first;
            singleInstance = new Mutex(true, "Mkw100Editor.SingleInstance", out first);
            if (!first)
            {
                ShowRunningInstance();
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnUnhandledException;

            // With some graphics drivers and display setups, WPF windows drawn by the GPU stay white.
            // This window is simple enough to draw without it.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            MainWindow = new MainWindow(ProfileStore.OpenDefault(), new KeyboardLink());
            MainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (singleInstance != null) singleInstance.Dispose();
            base.OnExit(e);
        }

        private static void ShowRunningInstance()
        {
            using (Process current = Process.GetCurrentProcess())
            {
                IntPtr window = Process.GetProcessesByName(current.ProcessName)
                    .Where(p => p.Id != current.Id && p.SessionId == current.SessionId)
                    .Select(p => p.MainWindowHandle)
                    .FirstOrDefault(handle => handle != IntPtr.Zero);
                if (window == IntPtr.Zero) return;
                if (NativeMethods.IsIconic(window)) NativeMethods.ShowWindow(window, NativeMethods.SW_RESTORE);
                NativeMethods.SetForegroundWindow(window);
            }
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            MessageBox.Show(
                "MKW100 Editor ran into a problem and has to close.\n\n" + e.Exception.Message,
                "MKW100 Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
