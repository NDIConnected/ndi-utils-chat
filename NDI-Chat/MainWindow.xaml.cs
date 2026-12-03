using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
using NdiChat.ViewModels;

namespace NdiChat;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        RestoreWindowBounds();
        _viewModel.ChatLines.CollectionChanged += (_, _) => ScrollListToEnd(ChatLogList);
        _viewModel.Diagnostics.CollectionChanged += (_, _) => ScrollListToEnd(DiagnosticsList);
        _viewModel.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(MainViewModel.StatusLine):
                    Title = $"NDI Chat — {_viewModel.StatusLine}";
                    break;
                case nameof(MainViewModel.IsStarted) when _viewModel.IsStarted:
                    Dispatcher.BeginInvoke(() => MessageTextBox.Focus());
                    break;
                case nameof(MainViewModel.IsDiagnosticsExpanded) when _viewModel.IsDiagnosticsExpanded:
                    ScrollListToEnd(DiagnosticsList);
                    break;
            }
        };
        StateChanged += (_, _) => UpdateMaxRestoreGlyph();
        ContentRendered += (_, _) => ScrollListToEnd(ChatLogList);
        Title = $"NDI Chat — {_viewModel.StatusLine}";
    }

    private void RestoreWindowBounds()
    {
        var (left, top, width, height) = _viewModel.GetSavedWindowBounds();
        if (width >= MinWidth && height >= MinHeight)
        {
            Width = width.Value;
            Height = height.Value;
        }

        if (left.HasValue && top.HasValue)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left.Value;
            Top = top.Value;
        }
    }

    private void MessageTextBox_OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (_viewModel.SendCommand.CanExecute(null))
            {
                _viewModel.SendCommand.Execute(null);
            }

            // Never insert a bare newline on Enter; Shift+Enter is the newline gesture.
            e.Handled = true;
        }
    }

    private static void ScrollListToEnd(ListBox listBox)
    {
        if (listBox.Items.Count == 0)
        {
            return;
        }

        listBox.Dispatcher.BeginInvoke(() =>
        {
            if (listBox.Items.Count > 0)
            {
                listBox.ScrollIntoView(listBox.Items[^1]);
            }
        });
    }

    private void CopyMessageText_OnClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ChatLineViewModel line)
        {
            Clipboard.SetText(line.Text);
        }
    }

    private void CopyMessageLine_OnClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ChatLineViewModel line)
        {
            Clipboard.SetText(line.DisplayText);
        }
    }

    private void ClearChatButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.ClearChatCommand.CanExecute(null))
        {
            return;
        }

        var answer = MessageBox.Show(
            this,
            $"Delete all messages of session \"{_viewModel.SessionId}\" from this computer?\n\n" +
            "Other participants keep their copy. The history file goes to the Recycle Bin.",
            "Clear chat",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning,
            MessageBoxResult.Cancel);

        if (answer == MessageBoxResult.OK)
        {
            _viewModel.ClearChatCommand.Execute(null);
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyCustomChrome();
        TryDisableRoundedCorners();
        if (PresentationSource.FromVisual(this) is HwndSource source)
        {
            source.AddHook(WndProc);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        if (!bounds.IsEmpty)
        {
            _viewModel.ApplyWindowBounds(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        }

        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        try
        {
            if (WindowState == WindowState.Maximized)
            {
                // Restore under the cursor so dragging a maximized window feels native.
                var mouse = PointToScreen(e.GetPosition(this));
                var ratio = e.GetPosition(this).X / ActualWidth;
                var source = PresentationSource.FromVisual(this);
                var toDip = source?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;
                var mouseDip = toDip.Transform(mouse);
                WindowState = WindowState.Normal;
                Left = mouseDip.X - RestoreBounds.Width * ratio;
                Top = mouseDip.Y - 17;
            }

            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove can throw if the button was released already.
        }
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaxRestoreButton_OnClick(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void UpdateMaxRestoreGlyph()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaxRestoreButton.Content = maximized ? "" : "";
        MaxRestoreButton.ToolTip = maximized ? "Restore" : "Maximize";
    }

    private void TryDisableRoundedCorners()
    {
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_DONOTROUND = 1;

        try
        {
            var handle = new WindowInteropHelper(this).EnsureHandle();
            int preference = DWMWCP_DONOTROUND;
            _ = DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
            // best effort
        }
    }

    private void ApplyCustomChrome()
    {
        try
        {
            var chrome = new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(this, chrome);
        }
        catch
        {
            // best effort
        }
    }

    // ===== Keep a maximized borderless window inside the monitor work area (taskbar visible). =====

    private const int WM_GETMINMAXINFO = 0x0024;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            var monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
            {
                var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
                var work = info.rcWork;
                var area = info.rcMonitor;
                mmi.ptMaxPosition.X = work.Left - area.Left;
                mmi.ptMaxPosition.Y = work.Top - area.Top;
                mmi.ptMaxSize.X = work.Right - work.Left;
                mmi.ptMaxSize.Y = work.Bottom - work.Top;
                Marshal.StructureToPtr(mmi, lParam, true);
            }
        }

        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
}
