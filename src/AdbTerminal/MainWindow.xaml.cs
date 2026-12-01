using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AdbTerminal.Models;
using AdbTerminal.Services;

namespace AdbTerminal;

public partial class MainWindow : Window
{
    private const int MaxChatParagraphs = 2000;

    private static readonly IReadOnlyDictionary<ChatColor, SolidColorBrush> BrushesByColor =
        CreateFrozenBrushes();

    private readonly AdbRunner _adb = new();
    private readonly CommandDispatcher _dispatcher;
    private readonly List<string> _history = new();
    private readonly DispatcherTimer _deviceTimer;

    private int _historyIndex;
    private SuggestionResult _lastSuggestions = new();
    private bool _isExecuting;

    public MainWindow()
    {
        InitializeComponent();

        _dispatcher = new CommandDispatcher(_adb);
        _adb.RunningStateChanged += OnRunningStateChanged;

        _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _deviceTimer.Tick += async (_, _) => await RefreshDeviceCountAsync();

        ChatLog.Document.Blocks.Clear();
        AppendLine(ChatLine.Of(
            new ChatSegment("[ADB] ", ChatColor.Green),
            new ChatSegment("ADB-Terminal (Minecraft Chatbox) siap! Ketik ", ChatColor.Gray),
            new ChatSegment("/", ChatColor.Yellow),
            new ChatSegment(" untuk perintah, ", ChatColor.Gray),
            new ChatSegment("Tab", ChatColor.Cyan),
            new ChatSegment(" autocomplete, ", ChatColor.Gray),
            new ChatSegment("/help", ChatColor.Yellow),
            new ChatSegment(" untuk panduan.", ChatColor.Gray)));

        Loaded += async (_, _) =>
        {
            ChatInput.Focus();
            await RefreshDeviceCountAsync();
            _deviceTimer.Start();
        };

        Closed += (_, _) =>
        {
            _deviceTimer.Stop();
            _adb.StopActiveProcess();
        };
    }

    private static IReadOnlyDictionary<ChatColor, SolidColorBrush> CreateFrozenBrushes()
    {
        var map = new Dictionary<ChatColor, SolidColorBrush>
        {
            [ChatColor.Green] = MakeBrush("#55FF55"),
            [ChatColor.DarkGreen] = MakeBrush("#00AA00"),
            [ChatColor.Yellow] = MakeBrush("#FFFF55"),
            [ChatColor.Cyan] = MakeBrush("#55FFFF"),
            [ChatColor.DarkCyan] = MakeBrush("#00AAAA"),
            [ChatColor.Red] = MakeBrush("#FF5555"),
            [ChatColor.DarkRed] = MakeBrush("#AA0000"),
            [ChatColor.Magenta] = MakeBrush("#FF55FF"),
            [ChatColor.Gray] = MakeBrush("#AAAAAA"),
            [ChatColor.DarkGray] = MakeBrush("#666666"),
            [ChatColor.White] = MakeBrush("#FFFFFF")
        };
        return map;

        static SolidColorBrush MakeBrush(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
            b.Freeze();
            return b;
        }
    }

    private void OnRunningStateChanged(bool isRunning)
    {
        Dispatcher.BeginInvoke(() =>
        {
            StopBtn.Visibility = isRunning ? Visibility.Visible : Visibility.Collapsed;
        });
    }

    private async Task RefreshDeviceCountAsync()
    {
        try
        {
            var devices = await _adb.GetConnectedDevicesAsync();
            DevicePillBtn.Content = $"DEVICES: {devices.Count}";
            DevicePillBtn.Foreground = devices.Count > 0
                ? BrushesByColor[ChatColor.Green]
                : BrushesByColor[ChatColor.Gray];
        }
        catch
        {
            DevicePillBtn.Content = "DEVICES: ?";
            DevicePillBtn.Foreground = BrushesByColor[ChatColor.Red];
        }
    }

    private void Emit(ChatLine line)
    {
        if (Dispatcher.CheckAccess())
        {
            AppendLine(line);
        }
        else
        {
            Dispatcher.BeginInvoke(() => AppendLine(line));
        }
    }

    private void AppendLine(ChatLine line)
    {
        var para = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
        foreach (var seg in line.Segments)
        {
            var run = new Run(seg.Text)
            {
                Foreground = BrushesByColor.TryGetValue(seg.Color, out var brush)
                    ? brush
                    : BrushesByColor[ChatColor.White]
            };
            para.Inlines.Add(run);
        }

        ChatLog.Document.Blocks.Add(para);
        while (ChatLog.Document.Blocks.Count > MaxChatParagraphs)
        {
            ChatLog.Document.Blocks.Remove(ChatLog.Document.Blocks.FirstBlock);
        }
        ChatLog.ScrollToEnd();
    }

    private void RefreshSuggestions()
    {
        var buf = ChatInput.Text;
        var sug = SuggestionEngine.GetSuggestions(buf);
        _lastSuggestions = sug;

        GhostText.Text = !string.IsNullOrEmpty(sug.GhostHint) && ChatInput.CaretIndex == buf.Length
            ? $"{buf}{sug.GhostHint}"
            : string.Empty;

        if (sug.Items.Count > 0)
        {
            SuggestList.ItemsSource = sug.Items;
            SuggestList.SelectedIndex = 0;
            SuggestBox.Visibility = Visibility.Visible;
        }
        else
        {
            SuggestList.ItemsSource = null;
            SuggestBox.Visibility = Visibility.Collapsed;
        }
    }

    private void CompleteSelectedSuggestion()
    {
        if (SuggestList.SelectedItem is not SuggestionItem item) return;
        var newText = SuggestionEngine.ApplySuggestion(
            ChatInput.Text,
            _lastSuggestions.TokenStart,
            _lastSuggestions.TokenLength,
            item.Insert);
        ChatInput.Text = newText;
        ChatInput.CaretIndex = newText.Length;
        ChatInput.Focus();
    }

    private async Task ExecuteInputAsync(string lineToRun)
    {
        if (string.IsNullOrWhiteSpace(lineToRun)) return;

        if (_history.Count == 0 || _history[^1] != lineToRun)
        {
            _history.Add(lineToRun);
        }
        _historyIndex = _history.Count;

        if (_isExecuting)
        {
            var quickTokens = CommandDispatcher.SplitCommandLine(lineToRun);
            if (quickTokens.Count > 0 && quickTokens[0].Equals("/stop", StringComparison.OrdinalIgnoreCase))
            {
                _adb.StopActiveProcess();
                Emit(ChatLine.Single("[ADB] Sinyal stop dikirim.", ChatColor.Yellow));
                return;
            }
            Emit(ChatLine.Single("[ADB] Perintah sebelumnya masih berjalan. Klik STOP atau ketik /stop untuk menghentikan.", ChatColor.Yellow));
            return;
        }

        _isExecuting = true;
        try
        {
            await _dispatcher.ExecuteLineAsync(
                lineToRun,
                Emit,
                () => Dispatcher.BeginInvoke(() => ChatLog.Document.Blocks.Clear()),
                () => Dispatcher.BeginInvoke(Close));
            await RefreshDeviceCountAsync();
        }
        finally
        {
            _isExecuting = false;
        }
    }

    private void HeaderBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
        }
        else if (e.LeftButton == MouseButtonState.Pressed)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            DragMove();
        }
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private async void DevicePillBtn_Click(object sender, RoutedEventArgs e)
    {
        await ExecuteInputAsync("/dev list");
        ChatInput.Focus();
    }

    private void StopBtn_Click(object sender, RoutedEventArgs e)
    {
        _adb.StopActiveProcess();
        ChatInput.Focus();
    }

    private void PinBtn_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        PinBtn.Content = Topmost ? "PIN: ON" : "PIN: OFF";
        ChatInput.Focus();
    }

    private void ClearBtn_Click(object sender, RoutedEventArgs e)
    {
        ChatLog.Document.Blocks.Clear();
        ChatInput.Focus();
    }

    private void MinBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxBtn_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void ChatInput_TextChanged(object sender, TextChangedEventArgs e) => RefreshSuggestions();

    private void SuggestList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => CompleteSelectedSuggestion();

    private async void ChatInput_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.C && ChatInput.SelectionLength == 0 && _adb.IsRunning)
        {
            _adb.StopActiveProcess();
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Tab:
                if (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0)
                {
                    CompleteSelectedSuggestion();
                    e.Handled = true;
                }
                break;

            case Key.Up:
                if (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0)
                {
                    var idx = SuggestList.SelectedIndex;
                    SuggestList.SelectedIndex = idx <= 0 ? SuggestList.Items.Count - 1 : idx - 1;
                    SuggestList.ScrollIntoView(SuggestList.SelectedItem);
                    e.Handled = true;
                }
                else if (_history.Count > 0)
                {
                    if (_historyIndex > 0) _historyIndex--;
                    ChatInput.Text = _history[_historyIndex];
                    ChatInput.CaretIndex = ChatInput.Text.Length;
                    e.Handled = true;
                }
                break;

            case Key.Down:
                if (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0)
                {
                    SuggestList.SelectedIndex = (SuggestList.SelectedIndex + 1) % SuggestList.Items.Count;
                    SuggestList.ScrollIntoView(SuggestList.SelectedItem);
                    e.Handled = true;
                }
                else if (_history.Count > 0)
                {
                    if (_historyIndex < _history.Count - 1)
                    {
                        _historyIndex++;
                        ChatInput.Text = _history[_historyIndex];
                    }
                    else
                    {
                        _historyIndex = _history.Count;
                        ChatInput.Text = string.Empty;
                    }
                    ChatInput.CaretIndex = ChatInput.Text.Length;
                    e.Handled = true;
                }
                break;

            case Key.Return:
            {
                var line = ChatInput.Text;
                ChatInput.Text = string.Empty;
                e.Handled = true;
                await ExecuteInputAsync(line);
                break;
            }

            case Key.Escape:
                if (ChatInput.Text.Length > 0)
                {
                    ChatInput.Text = string.Empty;
                }
                else
                {
                    Close();
                }
                e.Handled = true;
                break;
        }
    }
}
