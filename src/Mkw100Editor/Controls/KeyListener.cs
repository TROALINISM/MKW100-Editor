using System;
using System.Windows.Interop;
using Mkw100Editor.Model;

namespace Mkw100Editor.Controls
{
    /// <summary>
    /// Reads keys by their place on the keyboard while the editor's window is in front. The keys do nothing else in that time,
    /// so that Space, Enter or Alt+F4 can be recorded too.
    /// </summary>
    internal sealed class KeyListener
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int PrintScreen = 0x46;

        private readonly Action<byte, bool, int> received;

        /// <param name="received">Gets the USB HID key, whether it went down, and the time in milliseconds.</param>
        public KeyListener(Action<byte, bool, int> received)
        {
            this.received = received;
        }

        public bool IsOn { get; private set; }

        public void Start()
        {
            if (IsOn) return;
            IsOn = true;
            ComponentDispatcher.ThreadPreprocessMessage += OnMessage;
        }

        public void Stop()
        {
            if (!IsOn) return;
            IsOn = false;
            ComponentDispatcher.ThreadPreprocessMessage -= OnMessage;
        }

        private void OnMessage(ref MSG message, ref bool handled)
        {
            bool down = message.message == WM_KEYDOWN || message.message == WM_SYSKEYDOWN;
            if (!down && message.message != WM_KEYUP && message.message != WM_SYSKEYUP) return;
            handled = true;

            long details = message.lParam.ToInt64();
            bool repeated = down && (details & (1L << 30)) != 0;
            int code = KeyNames.FromScanCode((int)(details >> 16) & 0xFF, (details & (1L << 24)) != 0);
            if (repeated || code == 0) return;

            // Windows only tells when this key goes up
            if (code == PrintScreen && !down) received((byte)code, true, message.time);
            if (IsOn && !(code == PrintScreen && down)) received((byte)code, down, message.time);
        }
    }
}
