using System;
using System.Runtime.InteropServices;
using RidgeKey.Core;

namespace RidgeKey.App
{
    /// <summary>
    /// Low-level keyboard hook active only while the RidgeKey overlay is shown.
    /// Blocks Win shortcuts except Win+L (deliberate fallback to the Windows lock screen),
    /// plus Alt+Tab, Alt+Esc, Alt+F4, Alt+Space and Ctrl+Esc / Ctrl+Shift+Esc.
    /// Ctrl+Alt+Del is a secure attention sequence and cannot be intercepted.
    /// </summary>
    internal sealed class KeyboardHook : IDisposable
    {
        private readonly Native.LowLevelKeyboardProc _proc;
        private IntPtr _hookId = IntPtr.Zero;
        private bool _altDown;
        private bool _ctrlDown;
        private bool _lwinDown;
        private bool _rwinDown;
        private bool _winComboAllowed;
        private bool _disposed;

        public KeyboardHook()
        {
            _proc = HookProc;
        }

        public bool Install()
        {
            if (_disposed)
            {
                return false;
            }

            if (_hookId != IntPtr.Zero)
            {
                return true;
            }

            IntPtr module = Native.GetModuleHandle(null);
            _hookId = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _proc, module, 0);
            if (_hookId == IntPtr.Zero)
            {
                Log.Warn("Keyboard hook install failed (Win32 " + Marshal.GetLastWin32Error() + ").");
                return false;
            }

            _altDown = false;
            _ctrlDown = false;
            _lwinDown = false;
            _rwinDown = false;
            _winComboAllowed = false;
            return true;
        }

        public void Uninstall()
        {
            if (_hookId != IntPtr.Zero)
            {
                try
                {
                    Native.UnhookWindowsHookEx(_hookId);
                }
                catch (Exception ex)
                {
                    Log.Warn("Keyboard hook uninstall failed: " + ex.Message);
                }

                _hookId = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            Uninstall();
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                    bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                    if (down || up)
                    {
                        var info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                        int vk = (int)info.vkCode;

                        // Allow the Win keydown so Win+L can still reach Windows; suppress Win
                        // keyup unless the L combination was allowed, which prevents Start.
                        if (vk == Native.VK_LWIN || vk == Native.VK_RWIN)
                        {
                            if (down)
                            {
                                UpdateModifier(vk, true);
                                return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
                            }

                            bool allowWinUp = _winComboAllowed;
                            UpdateModifier(vk, false);
                            if (!_lwinDown && !_rwinDown)
                            {
                                _winComboAllowed = false;
                            }

                            if (allowWinUp)
                            {
                                return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
                            }

                            return new IntPtr(1);
                        }

                        bool winDown = _lwinDown || _rwinDown;
                        UpdateModifier(vk, down);

                        if (winDown)
                        {
                            if (down)
                            {
                                // Win+L is the documented fallback to the real Windows lock screen.
                                if (vk == Native.VK_L && !_altDown && !_ctrlDown)
                                {
                                    _winComboAllowed = true;
                                    return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
                                }

                                _winComboAllowed = false;
                                return new IntPtr(1);
                            }

                            if (vk == Native.VK_L && _winComboAllowed)
                            {
                                return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
                            }

                            return new IntPtr(1);
                        }

                        if (IsModifierKey(vk))
                        {
                            return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
                        }

                        if (_altDown && (vk == Native.VK_TAB || vk == Native.VK_ESCAPE || vk == Native.VK_F4 || vk == Native.VK_SPACE))
                        {
                            return new IntPtr(1);
                        }

                        if (_ctrlDown && vk == Native.VK_ESCAPE)
                        {
                            return new IntPtr(1);
                        }
                    }
                }
                catch
                {
                    // A hook must never throw into the system's input chain.
                }
            }

            return Native.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private void UpdateModifier(int vk, bool down)
        {
            switch (vk)
            {
                case Native.VK_LMENU:
                case Native.VK_RMENU:
                case Native.VK_MENU:
                    _altDown = down;
                    break;
                case Native.VK_LCONTROL:
                case Native.VK_RCONTROL:
                case Native.VK_CONTROL:
                    _ctrlDown = down;
                    break;
                case Native.VK_LWIN:
                    _lwinDown = down;
                    break;
                case Native.VK_RWIN:
                    _rwinDown = down;
                    break;
            }
        }

        private static bool IsModifierKey(int vk)
        {
            return vk == Native.VK_LMENU || vk == Native.VK_RMENU || vk == Native.VK_MENU ||
                   vk == Native.VK_LCONTROL || vk == Native.VK_RCONTROL || vk == Native.VK_CONTROL ||
                   vk == Native.VK_LSHIFT || vk == Native.VK_RSHIFT || vk == Native.VK_SHIFT;
        }
    }
}
