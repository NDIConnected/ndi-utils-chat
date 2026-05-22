using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Shell;
using System.Collections.Specialized;
using NdiChatPoc.ViewModels;

namespace NdiChatPoc;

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
            if (e.PropertyName is nameof(MainViewModel.StatusLine))
            {
                Title = $"NDI Chat — {_viewModel.StatusLine}";
            }
        };
        Title = $"NDI Chat — {_viewModel.StatusLine}";
    }

    private void RestoreWindowBounds()
    {
        var (left, top, width, height) = _viewModel.GetSavedWindowBounds();
        if (width >= 420 && height >= 400)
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
                e.Handled = true;
            }
        }
    }

    private static void ScrollListToEnd(ListBox listBox)
    {
        if (listBox.Items.Count == 0)
        {
            return;
        }

        listBox.Dispatcher.BeginInvoke(() => listBox.ScrollIntoView(listBox.Items[^1]));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyCustomChrome();
        TryDisableRoundedCorners();
    }

    protected override void OnClosed(EventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            _viewModel.ApplyWindowBounds(Left, Top, Width, Height);
        }

        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void TitleBar_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            try
            {
                DragMove();
            }
            catch
            {
                // ignore drag exceptions
            }
        }
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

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

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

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
}
