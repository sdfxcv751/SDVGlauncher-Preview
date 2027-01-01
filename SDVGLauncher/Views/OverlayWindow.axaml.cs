using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Threading;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

/// <summary>
/// Прозрачный оверлей поверх окна Minecraft: кастомный прицел по центру и меню PvP-настроек по Right Shift.
/// В закрытом состоянии окно сквозное для мыши (WS_EX_TRANSPARENT) и не забирает фокус.
/// </summary>
public partial class OverlayWindow : Window
{
    private OverlayViewModel _vm = null!;
    private DispatcherTimer? _timer;
    private IntPtr _hwnd;
    private IntPtr _lastGameHwnd;
    private IntPtr _checkedHwnd;
    private bool _checkedResult;
    private IntPtr _keyboardHook;
    private LowLevelKeyboardProc? _keyboardProc;
    private readonly Queue<long> _leftClicks = new();
    private readonly Queue<long> _rightClicks = new();
    private bool _clickThroughApplied;
    private bool _hasLastRect;
    private NativeRect _lastRect;
    private Avalonia.Point _dragStart;
    private string? _dragTarget;

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TRANSPARENT = 0x00000020L;
    private const long WS_EX_LAYERED = 0x00080000L;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const long WS_EX_NOACTIVATE = 0x08000000L;
    private bool _menuKeyDown;
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_LBUTTON = 0x01;
    private const int VK_RBUTTON = 0x02;
    private const int VK_W = 0x57;
    private const int VK_A = 0x41;
    private const int VK_S = 0x53;
    private const int VK_D = 0x44;
    private const int VK_SPACE = 0x20;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    private delegate IntPtr LowLevelKeyboardProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref NativePoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X, Y;
    }

    /// <summary>Прямоугольник клиентской области окна (без рамки и заголовка) в экранных координатах.</summary>
    private static bool TryGetClientScreenRect(IntPtr hWnd, out NativeRect rect)
    {
        rect = default;
        if (hWnd == IntPtr.Zero) return false;
        if (!GetClientRect(hWnd, out var client)) return false;
        var origin = new NativePoint { X = 0, Y = 0 };
        if (!ClientToScreen(hWnd, ref origin)) return false;
        rect = new NativeRect
        {
            Left = origin.X,
            Top = origin.Y,
            Right = origin.X + client.Right,
            Bottom = origin.Y + client.Bottom
        };
        return true;
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    private static void ForceForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            var fg = GetForegroundWindow();
            var fgThread = GetWindowThreadProcessId(fg, out _);
            var cur = GetCurrentThreadId();
            var attached = fgThread != 0 && fgThread != cur && AttachThreadInput(cur, fgThread, true);
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            if (attached) AttachThreadInput(cur, fgThread, false);
        }
        catch { }
    }

    public OverlayWindow()
    {
        InitializeComponent();
        Opened += (_, _) => StartTracking();
        Closed += (_, _) => StopTracking();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _vm?.IsMenuOpen == true)
            {
                SetMenuOpen(false);
                e.Handled = true;
            }
        };
    }

    public OverlayWindow(OverlayViewModel vm) : this()
    {
        _vm = vm;
        DataContext = vm;
    }

    private void StartTracking()
    {
        try
        {
            _hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        }
        catch
        {
            _hwnd = IntPtr.Zero;
        }

        ApplyClickThrough(true);
        _keyboardProc = KeyboardHookCallback;
        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, GetModuleHandle(null), 0);
        _vm.CrosshairVisible = false;


        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
    }

    private void StopTracking()
    {
        if (_timer is not null)
        {
            _timer.Stop();
            _timer = null;
        }
        if (_keyboardHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
        _keyboardProc = null;
        _vm.IsMenuOpen = false;
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && Marshal.ReadInt32(lParam) == _vm.MenuVirtualKey)
        {
            var foreground = GetForegroundWindow();
            var down = wParam.ToInt32() is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (!down) _menuKeyDown = false;
            if (_lastGameHwnd != IntPtr.Zero && (foreground == _lastGameHwnd || foreground == _hwnd))
            {
                if (down && !_menuKeyDown)
                {
                    _menuKeyDown = true;
                    Dispatcher.UIThread.Post(() => SetMenuOpen(!_vm.IsMenuOpen));
                }
                return new IntPtr(1);
            }
        }
        return CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    private void ApplyClickThrough(bool clickThrough)
    {
        if (_hwnd == IntPtr.Zero) return;
        try
        {
            var style = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
            style |= WS_EX_LAYERED | WS_EX_TOOLWINDOW;
            if (clickThrough)
            {
                style |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
            }
            else
            {
                style &= ~(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE);
            }
            SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(style));
            _clickThroughApplied = clickThrough;
        }
        catch
        {
            // Если платформа не поддерживает Win32-стили — оверлей просто останется обычным окном.
        }
    }

    private void OnTick()
    {
        try { OnTickCore(); }
        catch { /* оверлей не должен ронять игру из-за случайной ошибки Win32 */ }
    }

    private void OnTickCore()
    {
        if (_hwnd == IntPtr.Zero || _vm is null) return;

        var fg = GetForegroundWindow();
        var gameInFront = false;

        if (IsMinecraftWindow(fg))
        {
            _lastGameHwnd = fg;
            gameInFront = true;
        }
        else if (_vm.IsMenuOpen && _lastGameHwnd != IntPtr.Zero && (fg == _hwnd || fg == IntPtr.Zero))
        {
            // Меню открыто — фокус у нашего оверлея, игра остаётся под ним.
            gameInFront = true;
        }
        else if (_vm.IsMenuOpen && _lastGameHwnd != IntPtr.Zero && !GetWindowRect(_lastGameHwnd, out _))
        {
            _lastGameHwnd = IntPtr.Zero;
        }

        if (gameInFront)
        {
            UpdateHud();
            _vm.PollGameTelemetry();
        }
        else
        {
            _vm.UpdateGameTelemetry(null);
        }
        _vm.IsGameActive = gameInFront;

        if (!gameInFront || _lastGameHwnd == IntPtr.Zero)
        {
            if (_vm.IsMenuOpen) SetMenuOpen(false);
            if (_vm.CrosshairVisible) _vm.CrosshairVisible = false;
            return;
        }

        if (_lastGameHwnd != IntPtr.Zero && TryGetClientScreenRect(_lastGameHwnd, out var rect))
        {
            // Свёрнутое окно (координаты -32000) не считаем активной игрой.
            if (rect.Width < 64 || rect.Height < 64 || rect.Left <= -30000 || rect.Top <= -30000)
            {
                if (_vm.IsMenuOpen) SetMenuOpen(false);
                if (_vm.CrosshairVisible) _vm.CrosshairVisible = false;
                return;
            }

            if (!_hasLastRect || rect.Left != _lastRect.Left || rect.Top != _lastRect.Top ||
                rect.Right != _lastRect.Right || rect.Bottom != _lastRect.Bottom)
            {
                _lastRect = rect;
                _hasLastRect = true;
                SetWindowPos(_hwnd, HWND_TOPMOST, rect.Left, rect.Top, rect.Width, rect.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            else if (_clickThroughApplied != (!_vm.IsMenuOpen && !_vm.IsHudEditor))
            {
                ApplyClickThrough(!_vm.IsMenuOpen && !_vm.IsHudEditor);
            }
            else
            {
                // Держим оверлей поверх игры, не забирая фокус.
                SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE);
            }
        }

        var visible = _vm.CrosshairEnabled;
        if (_vm.CrosshairVisible != visible)
            _vm.CrosshairVisible = visible;
    }

    private void UpdateHud()
    {
        var now = Environment.TickCount64;
        if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 && !_leftMouseWasDown) _leftClicks.Enqueue(now);
        if ((GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0 && !_rightMouseWasDown) _rightClicks.Enqueue(now);
        _leftMouseWasDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        _rightMouseWasDown = (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;
        while (_leftClicks.Count > 0 && now - _leftClicks.Peek() > 1000) _leftClicks.Dequeue();
        while (_rightClicks.Count > 0 && now - _rightClicks.Peek() > 1000) _rightClicks.Dequeue();
        _vm.UpdateInputHud(_leftClicks.Count, _rightClicks.Count,
            IsKeyDown(VK_W), IsKeyDown(VK_A), IsKeyDown(VK_S), IsKeyDown(VK_D), IsKeyDown(VK_SPACE));
    }

    private bool _leftMouseWasDown;
    private bool _rightMouseWasDown;

    private static bool IsKeyDown(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    private void SetMenuOpen(bool open)
    {
        if (_vm is null || _vm.IsMenuOpen == open) return;
        _vm.IsMenuOpen = open;
        ApplyClickThrough(!open && !_vm.IsHudEditor);
        if (open)
        {
            ClampMenu();
            ForceForeground(_hwnd);
            Activate();
        }
        else if (GetForegroundWindow() == _hwnd) ForceForeground(_lastGameHwnd);
    }

    private void ClampMenu()
    {
        var x = Math.Max(0, (Bounds.Width - 720) / 2);
        var y = Math.Max(0, (Bounds.Height - 480) / 2);
        _vm.MenuOffsetX = Math.Clamp(_vm.MenuOffsetX, -x, x);
        _vm.MenuOffsetY = Math.Clamp(_vm.MenuOffsetY, -y, y);
    }

    private void Menu_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (_vm != null) ClampMenu();
    }

    private bool IsMinecraftWindow(IntPtr h)
    {
        if (h == IntPtr.Zero) return false;
        if (h == _hwnd) return false;
        if (h == _checkedHwnd) return _checkedResult;

        var result = false;
        try
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pid != 0)
            {
                using var proc = Process.GetProcessById((int)pid);
                var name = proc.ProcessName.ToLowerInvariant();
                var isJava = name.StartsWith("java") || name.Contains("minecraft");
                if (isJava)
                {
                    var sb = new StringBuilder(256);
                    GetWindowText(h, sb, sb.Capacity);
                    var title = sb.ToString();
                    result = title.Contains("Minecraft", StringComparison.OrdinalIgnoreCase) || name.Contains("minecraft");
                }
            }
        }
        catch
        {
            result = false;
        }

        _checkedHwnd = h;
        _checkedResult = result;
        return result;
    }

    private void HudItem_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control control || (!_vm.IsHudEditor && control.Tag as string != "menu") || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _dragTarget = control.Tag as string;
        _dragStart = e.GetPosition(this);
        e.Pointer.Capture(control);
        e.Handled = true;
    }

    private void HudItem_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragTarget is null) return;
        var p = e.GetPosition(this);
        var dx = p.X - _dragStart.X;
        var dy = p.Y - _dragStart.Y;
        _dragStart = p;
        if (_dragTarget == "menu")
        {
            _vm.MenuOffsetX += dx;
            _vm.MenuOffsetY += dy;
            ClampMenu();
        }
        else if (_dragTarget == "CPS")
        {
            _vm.CpsHudX = Math.Clamp(_vm.CpsHudX + dx, 0, Math.Max(0, Bounds.Width - 100));
            _vm.CpsHudY = Math.Clamp(_vm.CpsHudY + dy, 0, Math.Max(0, Bounds.Height - 60));
        }
        else
        {
            _vm.KeysHudX = Math.Clamp(_vm.KeysHudX - dx, -Math.Max(0, Bounds.Width - 100), 0);
            _vm.KeysHudY = Math.Clamp(_vm.KeysHudY - dy, -Math.Max(0, Bounds.Height - 100), 0);
        }
    }

    private void HudItem_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragTarget is null) return;
        _dragTarget = null;
        e.Pointer.Capture(null);
        _vm.IsHudEditor = false;
        _vm.SaveProfileCommand.Execute(null);
    }

    private void Swatch_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex })
            _vm.SetColor(hex);
    }

    private void CloseMenu_Click(object? sender, RoutedEventArgs e) => SetMenuOpen(false);
}
