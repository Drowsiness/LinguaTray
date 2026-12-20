using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace LinguaTray;

internal sealed class SelectionMonitor : IDisposable
{
    private readonly NativeMethods.LowLevelMouseProc _mouseCallback;
    private readonly NativeMethods.LowLevelKeyboardProc _keyboardCallback;
    private readonly Action<Point> _onLeftButtonUp;
    private readonly Action<Point> _onCopyShortcut;
    private readonly Action _onEscape;
    private readonly IntPtr _mouseHook;
    private readonly IntPtr _keyboardHook;
    private bool _disposed;

    internal SelectionMonitor(Action<Point> onLeftButtonUp, Action<Point> onCopyShortcut, Action onEscape)
    {
        _onLeftButtonUp = onLeftButtonUp;
        _onCopyShortcut = onCopyShortcut;
        _onEscape = onEscape;
        _mouseCallback = MouseHookCallback;
        _keyboardCallback = KeyboardHookCallback;
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, _mouseCallback, NativeMethods.GetModuleHandle(null), 0);
        if (_mouseHook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法监听鼠标选区。");

        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhKeyboardLl, _keyboardCallback, NativeMethods.GetModuleHandle(null), 0);
        if (_keyboardHook == IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法监听复制快捷键。");
        }
    }

    private IntPtr MouseHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && wParam.ToInt32() == NativeMethods.WmLButtonUp)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.MouseHookData>(lParam);
                _onLeftButtonUp(new Point(data.Point.X, data.Point.Y));
            }
            catch
            {
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && wParam.ToInt32() is NativeMethods.WmKeyUp or NativeMethods.WmSysKeyUp)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.KeyboardHookData>(lParam);
                if (data.VirtualKeyCode == NativeMethods.VkEscape)
                {
                    _onEscape();
                }
                else if (data.VirtualKeyCode == NativeMethods.VkC
                         && (NativeMethods.GetAsyncKeyState((int)NativeMethods.VkControl) & 0x8000) != 0)
                {
                    if (NativeMethods.GetCursorPos(out var cursor))
                        _onCopyShortcut(new Point(cursor.X, cursor.Y));
                }
            }
            catch
            {
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_keyboardHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_keyboardHook);
        if (_mouseHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_mouseHook);
    }
}

internal sealed class SelectionBubble : Form
{
    private readonly Label _button = new();
    private readonly ToolTip _toolTip = new() { ShowAlways = true };
    internal event Action? TranslateRequested;

    internal SelectionBubble()
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        ClientSize = new Size(38, 32);
        Padding = new Padding(1);
        Region = CreateRoundedRegion(ClientSize, 9);

        _button.Text = "A文";
        _button.UseMnemonic = false;
        _button.TextAlign = ContentAlignment.MiddleCenter;
        _button.Dock = DockStyle.Fill;
        _button.BackColor = AppTheme.Primary;
        _button.ForeColor = Color.White;
        _button.Font = AppTheme.CreateFont(8.5F, FontStyle.Bold);
        _button.Cursor = Cursors.Hand;
        _button.TabStop = true;
        _button.AccessibleRole = AccessibleRole.PushButton;
        _button.AccessibleName = "翻译所选文本";
        _button.Click += (_, _) => TranslateRequested?.Invoke();
        _button.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.KeyCode is Keys.Enter or Keys.Space)
            {
                eventArgs.Handled = true;
                TranslateRequested?.Invoke();
            }
        };
        _button.MouseEnter += (_, _) => _button.BackColor = AppTheme.PrimaryHover;
        _button.MouseLeave += (_, _) => _button.BackColor = AppTheme.Primary;
        _button.MouseDown += (_, _) => _button.BackColor = AppTheme.PrimaryDown;
        _button.MouseUp += (_, _) => _button.BackColor = AppTheme.PrimaryHover;
        _toolTip.SetToolTip(_button, "翻译所选文本");
        Controls.Add(_button);
        Disposed += (_, _) => _toolTip.Dispose();
        ApplyTheme();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        BeginInvoke((Action)(() =>
        {
            if (IsDisposed) return;
            ClientSize = new Size(38, 32);
            Region = CreateRoundedRegion(ClientSize, 9);
        }));
    }

    internal void ApplyTheme()
    {
        BackColor = AppTheme.Primary;
        _button.BackColor = AppTheme.Primary;
        Invalidate();
    }

    private static Region CreateRoundedRegion(Size size, int radius)
    {
        var diameter = radius * 2;
        using var path = new GraphicsPath();
        path.AddArc(0, 0, diameter, diameter, 180, 90);
        path.AddArc(size.Width - diameter, 0, diameter, diameter, 270, 90);
        path.AddArc(size.Width - diameter, size.Height - diameter, diameter, diameter, 0, 90);
        path.AddArc(0, size.Height - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return new Region(path);
    }
}
