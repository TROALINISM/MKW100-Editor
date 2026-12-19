using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Mkw100Editor.Device
{
    /// <summary>The keyboard's USB control channel: interface 0, 65-byte feature reports, report ID 0.</summary>
    public sealed class HidKeyboard : IKeyboardChannel, IDisposable
    {
        private const string ControlPathPart = "vid_03f0&pid_0b8f&mi_00";
        private const int ReportLength = 65;

        private readonly SafeFileHandle handle;

        private HidKeyboard(SafeFileHandle handle)
        {
            this.handle = handle;
        }

        /// <summary>Device path of a connected keyboard, or null.</summary>
        public static string FindPath()
        {
            var hid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
            IntPtr set = NativeMethods.SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);
            if (set == new IntPtr(-1)) return null;

            try
            {
                var data = new NativeMethods.SP_DEVICE_INTERFACE_DATA();
                data.cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVICE_INTERFACE_DATA));

                for (int i = 0; NativeMethods.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref data); i++)
                {
                    string path = ReadPath(set, ref data);
                    if (path != null && path.IndexOf(ControlPathPart, StringComparison.OrdinalIgnoreCase) >= 0) return path;
                }
                return null;
            }
            finally
            {
                NativeMethods.SetupDiDestroyDeviceInfoList(set);
            }
        }

        private static string ReadPath(IntPtr set, ref NativeMethods.SP_DEVICE_INTERFACE_DATA data)
        {
            int needed;
            NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out needed, IntPtr.Zero);
            if (needed <= 4) return null;

            IntPtr buffer = Marshal.AllocHGlobal(needed);
            try
            {
                // Size of the fixed part of SP_DEVICE_INTERFACE_DETAIL_DATA, which depends on the pointer size
                Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                return NativeMethods.SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, needed, out needed, IntPtr.Zero)
                    ? Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4))
                    : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        public static HidKeyboard Open()
        {
            string path = FindPath();
            if (path == null) throw new KeyboardException("The keyboard is not connected. Plug it in and try again.");

            // Windows keeps read and write access to keyboards for itself. A handle without either right
            // still carries feature reports, and it needs no administrator rights.
            SafeFileHandle handle = NativeMethods.CreateFile(path, 0, NativeMethods.FILE_SHARE_READ_WRITE,
                IntPtr.Zero, NativeMethods.OPEN_EXISTING, 0, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                string reason = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                handle.Dispose();
                throw new KeyboardException("Windows could not open the keyboard (" + reason.TrimEnd('.') + "). Close NGENUITY and try again.");
            }
            return new HidKeyboard(handle);
        }

        /// <summary>Device version as the keyboard reports it, such as "2102", or null.</summary>
        public string ReadVersion()
        {
            var attributes = new NativeMethods.HIDD_ATTRIBUTES();
            attributes.Size = Marshal.SizeOf(typeof(NativeMethods.HIDD_ATTRIBUTES));
            return NativeMethods.HidD_GetAttributes(handle, ref attributes) ? attributes.VersionNumber.ToString("X4") : null;
        }

        public bool Send(byte[] packet)
        {
            var report = new byte[ReportLength];
            Array.Copy(packet, 0, report, 1, packet.Length);
            return NativeMethods.HidD_SetFeature(handle, report, report.Length);
        }

        public byte[] Receive()
        {
            var report = new byte[ReportLength];
            if (!NativeMethods.HidD_GetFeature(handle, report, report.Length)) return null;

            var packet = new byte[ReportLength - 1];
            Array.Copy(report, 1, packet, 0, packet.Length);
            return packet;
        }

        public void SendNoise()
        {
            var report = new byte[ReportLength];
            new Random().NextBytes(report);
            if (report[0] == 0) report[0] = 1;
            NativeMethods.HidD_SetFeature(handle, report, report.Length);
        }

        public void Dispose()
        {
            handle.Dispose();
        }
    }

    /// <summary>A problem with the keyboard. The message is written for the user.</summary>
    public sealed class KeyboardException : Exception
    {
        public KeyboardException(string message) : base(message) { }
    }
}
