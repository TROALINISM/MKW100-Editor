using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Mkw100Editor.Device;
using Mkw100Editor.Storage;
using Mkw100Editor.Updates;

namespace Mkw100Editor
{
    public partial class App : Application
    {
        private Mutex singleInstance;
        private Updater updater;
        private MainWindow window;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Two programs that write at the same time would mix their packets
            singleInstance = new Mutex(false, "Mkw100Editor.SingleInstance");
            if (!TakeTurn())
            {
                singleInstance.Dispose();
                singleInstance = null;
                ShowRunningInstance();
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnUnhandledException;

            // With some graphics drivers and display setups, WPF windows drawn by the GPU stay white.
            // This window is simple enough to draw without it.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            updater = Updater.ForThisProgram();
            Task.Run(() => updater.CleanUp());

            window = new MainWindow(ProfileStore.OpenDefault(), new KeyboardLink(), updater);
            MainWindow = window;
            window.Show();
        }

        private bool TakeTurn()
        {
            try
            {
                return singleInstance.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                // The last one crashed, so it is our turn
                return true;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (singleInstance != null)
            {
                singleInstance.ReleaseMutex();
                singleInstance.Dispose();
            }
            // Only now, because the new version would not start beside this one
            if (window != null && window.RestartAfterClose) StartNewVersion();
            base.OnExit(e);
        }

        private void StartNewVersion()
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(updater.ProgramFile) { UseShellExecute = false })) { }
            }
            catch (Win32Exception error)
            {
                MessageBox.Show(
                    "The update is installed, but the editor could not start again. Start it yourself.\n\n" + error.Message,
                    "MKW100 Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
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
