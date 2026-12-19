using Mkw100Editor.Model;

namespace Mkw100Editor.Device
{
    /// <summary>What the window needs from the keyboard. Calls block, so run them in the background.</summary>
    public interface IKeyboardLink
    {
        /// <summary>Device version of the connected keyboard, "" if it is connected but does not say, or null if it is not connected.</summary>
        string FindVersion();

        /// <exception cref="KeyboardException">The lighting was not stored.</exception>
        void Write(LightingState state);

        /// <exception cref="KeyboardException">The key setup was not stored.</exception>
        void Write(KeySetup setup);
    }

    /// <summary>The real keyboard. Opens it for each call, so unplugging it in between does no harm.</summary>
    public sealed class KeyboardLink : IKeyboardLink
    {
        private readonly object gate = new object();

        public string FindVersion()
        {
            lock (gate)
            {
                if (HidKeyboard.FindPath() == null) return null;
                try
                {
                    using (HidKeyboard keyboard = HidKeyboard.Open()) return keyboard.ReadVersion() ?? "";
                }
                catch (KeyboardException)
                {
                    return "";
                }
            }
        }

        public void Write(LightingState state)
        {
            lock (gate)
            {
                using (HidKeyboard keyboard = HidKeyboard.Open()) LightingProtocol.Write(keyboard, state);
            }
        }

        public void Write(KeySetup setup)
        {
            lock (gate)
            {
                using (HidKeyboard keyboard = HidKeyboard.Open()) KeyProtocol.Write(keyboard, setup);
            }
        }
    }
}
