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

        /// <summary>The lighting in the keyboard.</summary>
        /// <param name="current">Keeps the settings of the effects that the keyboard is not showing.</param>
        /// <exception cref="KeyboardException">It could not be read.</exception>
        LightingState Read(LightingState current);

        /// <summary>The keys and macros in the keyboard.</summary>
        /// <param name="current">Gives known macros their names back, and keeps the macros that are not on a key.</param>
        /// <param name="unknown">How many keys do something this program does not know. They are normal in the result.</param>
        /// <exception cref="KeyboardException">They could not be read.</exception>
        KeySetup Read(KeySetup current, out int unknown);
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

        public LightingState Read(LightingState current)
        {
            lock (gate)
            {
                using (HidKeyboard keyboard = HidKeyboard.Open()) return LightingProtocol.Read(keyboard, current);
            }
        }

        public KeySetup Read(KeySetup current, out int unknown)
        {
            lock (gate)
            {
                using (HidKeyboard keyboard = HidKeyboard.Open()) return KeyProtocol.Read(keyboard, current, out unknown);
            }
        }
    }
}
