using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 全局热键辅助类
    /// </summary>
    public class HotKeyHelper
    {
        // Win32 API
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        // 修饰键常量
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        
        private const int WM_HOTKEY = 0x0312;

        private readonly Window _window;
        private readonly int _hotkeyId;
        private HwndSource _source;
        private Action _callback;

        public HotKeyHelper(Window window, int hotkeyId = 9000)
        {
            _window = window;
            _hotkeyId = hotkeyId;
        }

        /// <summary>
        /// 注册全局热键
        /// </summary>
        /// <param name="modifiersStr">修饰键字符串，如 "Ctrl+Alt"</param>
        /// <param name="keyStr">主键字符串，如 "Q"</param>
        /// <param name="callback">热键触发的回调</param>
        public bool Register(string modifiersStr, string keyStr, Action callback)
        {
            try
            {
                // 解析修饰键
                uint modifiers = ParseModifiers(modifiersStr);
                
                // 解析主键
                Key key = (Key)Enum.Parse(typeof(Key), keyStr);
                uint vkCode = (uint)KeyInterop.VirtualKeyFromKey(key);

                // 获取窗口句柄
                var helper = new WindowInteropHelper(_window);
                IntPtr handle = helper.Handle;

                if (handle == IntPtr.Zero)
                {
                    // 窗口还未创建，延迟注册
                    _window.SourceInitialized += (s, e) =>
                    {
                        Register(modifiersStr, keyStr, callback);
                    };
                    return true;
                }

                // 先注销旧的
                Unregister();

                // 注册热键
                bool success = RegisterHotKey(handle, _hotkeyId, modifiers, vkCode);
                
                if (success)
                {
                    _callback = callback;
                    
                    // 添加消息钩子
                    _source = HwndSource.FromHwnd(handle);
                    _source.AddHook(WndProc);
                }

                return success;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 注销热键
        /// </summary>
        public void Unregister()
        {
            try
            {
                var helper = new WindowInteropHelper(_window);
                IntPtr handle = helper.Handle;

                if (handle != IntPtr.Zero)
                {
                    UnregisterHotKey(handle, _hotkeyId);
                }

                if (_source != null)
                {
                    _source.RemoveHook(WndProc);
                    _source = null;
                }

                _callback = null;
            }
            catch
            {
                // 忽略错误
            }
        }

        /// <summary>
        /// 窗口消息处理
        /// </summary>
        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == _hotkeyId)
            {
                _callback?.Invoke();
                handled = true;
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// 解析修饰键字符串
        /// </summary>
        private uint ParseModifiers(string modifiersStr)
        {
            uint modifiers = 0;

            if (modifiersStr.Contains("Ctrl"))
                modifiers |= MOD_CONTROL;
            
            if (modifiersStr.Contains("Alt"))
                modifiers |= MOD_ALT;
            
            if (modifiersStr.Contains("Shift"))
                modifiers |= MOD_SHIFT;
            
            if (modifiersStr.Contains("Win"))
                modifiers |= MOD_WIN;

            return modifiers;
        }
    }
}






