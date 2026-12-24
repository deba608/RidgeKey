using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>Hidden message window that owns the Ctrl+Alt+L global hotkey.</summary>
    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private const int HotkeyId = 0x524B;
        private bool _registered;
        private bool _disposed;

        public bool IsRegistered
        {
            get { return _registered; }
        }

        public event EventHandler HotkeyPressed;

        public HotkeyWindow()
        {
            var cp = new CreateParams
            {
                Caption = "RidgeKeyHotkey",
                X = 0,
                Y = 0,
                Width = 0,
                Height = 0,
                Style = 0,
                ExStyle = 0,
                Parent = IntPtr.Zero
            };
            CreateHandle(cp);
        }

        public bool Register(bool enabled)
        {
            if (_disposed)
            {
                return false;
            }

            Unregister();
            if (!enabled)
            {
                return true;
            }

            bool ok = Native.RegisterHotKey(
                Handle,
                HotkeyId,
                Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT,
                (uint)Keys.L);
            if (ok)
            {
                _registered = true;
            }
            else
            {
                Log.Warn("Could not register Ctrl+Alt+L global hotkey (Win32 " + Marshal.GetLastWin32Error() + ").");
            }

            return ok;
        }

        public void Unregister()
        {
            if (_registered && Handle != IntPtr.Zero)
            {
                Native.UnregisterHotKey(Handle, HotkeyId);
                _registered = false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            Unregister();
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HotkeyId)
            {
                EventHandler handler = HotkeyPressed;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }

                return;
            }

            base.WndProc(ref m);
        }
    }
}
