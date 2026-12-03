using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using AdbTerminal.Models;
using AdbTerminal.Services;

namespace AdbTerminal;

public partial class MainWindow : Window
{
    private const int MaxChatParagraphs = 2000;
    private const uint MonitorDefaultToNearest = 0x00000002;

    private static readonly IReadOnlyDictionary<ChatColor, SolidColorBrush> BrushesByColor =
        CreateFrozenBrushes();

    private readonly AdbRunner _adb = new();
    private readonly CommandDispatcher _dispatcher;
    private readonly AppSettings _settings;
    private readonly List<string> _history = new();
    private readonly DispatcherTimer _deviceTimer;

    private int _historyIndex;
    private SuggestionResult _lastSuggestions = new();
    private bool _isExecuting;
    private bool _autoScroll = true;

    // Managed Windows WorkArea maximize state (tidak menutupi Taskbar)
    private bool _isMaximized;
    private Rect _restoreBounds;

    // Minecraft Brigadier Tab-cycling state
    private bool _isProgrammaticEdit;
    private bool _isCycling;
    private List<SuggestionItem> _cycleItems = new();
    private int _cycleIndex;
    private int _cycleStart;
    private int _cycleEnd;

    public MainWindow()
    {
        InitializeComponent();

        _settings = AppSettings.Load();
        Topmost = _settings.AlwaysOnTop;
        ApplyDisplaySettings(save: false);

        _dispatcher = new CommandDispatcher(_adb);
        _adb.RunningStateChanged += OnRunningStateChanged;

        _deviceTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _deviceTimer.Tick += async (_, _) => await RefreshDeviceCountAsync();

        ChatLog.Document.Blocks.Clear();
        AppendLine(ChatLine.Of(
            new ChatSegment("[Help] ", ChatColor.Cyan),
            new ChatSegment("Minecraft Java Chat & Commands siap! Ketik ", ChatColor.Gray),
            new ChatSegment("/", ChatColor.Yellow),
            new ChatSegment(" untuk perintah, ", ChatColor.Gray),
            new ChatSegment("Tab / Shift+Tab", ChatColor.Cyan),
            new ChatSegment(" cycle, ", ChatColor.Gray),
            new ChatSegment("/help", ChatColor.Yellow),
            new ChatSegment(" untuk panduan.", ChatColor.Gray)));

        Loaded += async (_, _) =>
        {
            ChatInput.Focus();
            var (sourceLabel, edPath, atPath, sgPath) = await Task.Run(() =>
            {
                var adbSrc = _adb.AdbSourceLabel;
                AdbRunner.EnsureToolsExtracted();
                AdbRunner.EnsureAllWorkspaceFolders();
                var ed = AdbRunner.ResolveJarTool("APKEDITOR_JAR", "APKEditor.jar", "APKEditor*.jar", "apkeditor*.jar");
                var (_, at) = AdbRunner.ResolveApktool();
                var sg = AdbRunner.ResolveJarTool("APKSIGNER_JAR", "uber-apk-signer.jar", "uber-apk-signer*.jar", "apksigner*.jar");
                return (adbSrc, ed, at, sg);
            });
            AppendLine(ChatLine.Of(
                new ChatSegment("[ADB] ", ChatColor.Green),
                new ChatSegment($"Platform Tools: {sourceLabel}", ChatColor.DarkCyan)));
            AppendLine(ChatLine.Of(
                new ChatSegment("[APKEditor] ", ChatColor.Yellow),
                new ChatSegment(edPath ?? "Belum ditemukan (/apkeditor path)", edPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
            AppendLine(ChatLine.Of(
                new ChatSegment("[Apktool] ", ChatColor.Magenta),
                new ChatSegment(atPath ?? "Belum ditemukan (/apktool path)", atPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
            AppendLine(ChatLine.Of(
                new ChatSegment("[APKSigner] ", ChatColor.Cyan),
                new ChatSegment(sgPath ?? "Belum ditemukan (/apksigner path)", sgPath is not null ? ChatColor.DarkCyan : ChatColor.Gray)));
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
            [ChatColor.DarkGray] = MakeBrush("#777777"),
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
            DevicePillText.Text = $"DEV: {devices.Count}";
            if (devices.Count > 0)
            {
                DeviceStatusDot.Fill = BrushesByColor[ChatColor.Green];
                DevicePillText.Foreground = BrushesByColor[ChatColor.Green];
            }
            else
            {
                DeviceStatusDot.Fill = BrushesByColor[ChatColor.Gray];
                DevicePillText.Foreground = BrushesByColor[ChatColor.White];
            }
        }
        catch
        {
            DevicePillText.Text = "DEV: ?";
            DeviceStatusDot.Fill = BrushesByColor[ChatColor.Red];
            DevicePillText.Foreground = BrushesByColor[ChatColor.Red];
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
        var para = new Paragraph { Margin = new Thickness(0, 1.5, 0, 1.5) };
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
        if (_autoScroll)
        {
            ChatScroll.ScrollToEnd();
        }
    }

    private void UpdateInputEmptyState()
    {
        var isEmpty = string.IsNullOrEmpty(ChatInput.Text);
        PlaceholderText.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        ClearInputBtn.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetInputProgrammatically(string text, int caretIndex)
    {
        _isProgrammaticEdit = true;
        try
        {
            ChatInput.Text = text;
            ChatInput.CaretIndex = Math.Clamp(caretIndex, 0, text.Length);
            UpdateInputEmptyState();
        }
        finally
        {
            _isProgrammaticEdit = false;
        }
    }

    private void ResetCycling()
    {
        _isCycling = false;
        _cycleItems = new List<SuggestionItem>();
        _cycleIndex = 0;
        _cycleStart = 0;
        _cycleEnd = 0;
    }

    private void UpdateBrigadierHint()
    {
        var buf = ChatInput.Text;
        if (string.IsNullOrEmpty(buf) || !buf.StartsWith('/'))
        {
            BrigadierHintBox.Visibility = Visibility.Collapsed;
            return;
        }

        var tokens = CommandDispatcher.SplitCommandLine(buf);
        if (tokens.Count == 0)
        {
            BrigadierHintBox.Visibility = Visibility.Collapsed;
            return;
        }

        var firstToken = tokens[0];
        var hasTrailingSpace = char.IsWhiteSpace(buf[^1]);

        if (HelpCatalog.TryResolve(firstToken, out var entry) && entry is not null)
        {
            var spaceIdx = entry.Usage.IndexOf(' ');
            if (spaceIdx > 0)
            {
                BrigadierCmdText.Text = entry.Usage[..spaceIdx];
                BrigadierCmdText.Foreground = BrushesByColor[ChatColor.Cyan];
                BrigadierArgsText.Text = entry.Usage[spaceIdx..];
            }
            else
            {
                BrigadierCmdText.Text = entry.Usage;
                BrigadierCmdText.Foreground = BrushesByColor[ChatColor.Cyan];
                BrigadierArgsText.Text = $" — {entry.Desc}";
            }
            BrigadierHintBox.Visibility = Visibility.Visible;
            return;
        }

        // Jika sudah mengetik spasi setelah command yang tidak dikenal -> merah ala error parser Brigadier Java
        if (hasTrailingSpace || tokens.Count > 1)
        {
            BrigadierCmdText.Text = $"Unknown command: {firstToken}";
            BrigadierCmdText.Foreground = BrushesByColor[ChatColor.Red];
            BrigadierArgsText.Text = " (ketik /help)";
            BrigadierHintBox.Visibility = Visibility.Visible;
            return;
        }

        BrigadierHintBox.Visibility = Visibility.Collapsed;
    }

    private void UpdateGhostHint()
    {
        var buf = ChatInput.Text;
        if (ChatInput.CaretIndex != buf.Length)
        {
            GhostText.Text = string.Empty;
            return;
        }

        if (_isCycling && _cycleItems.Count > 0 && _cycleIndex >= 0 && _cycleIndex < _cycleItems.Count)
        {
            var active = _cycleItems[_cycleIndex];
            if (_cycleStart == 0 && HelpCatalog.TryResolve(active.Insert, out var entry) && entry is not null)
            {
                if (entry.Usage.StartsWith(active.Insert, StringComparison.OrdinalIgnoreCase) && entry.Usage.Length > active.Insert.Length)
                {
                    GhostText.Text = $"{buf}{entry.Usage[active.Insert.Length..]}";
                    return;
                }
            }
            GhostText.Text = string.Empty;
            return;
        }

        if (SuggestBox.Visibility == Visibility.Visible && SuggestList.SelectedItem is SuggestionItem sel)
        {
            var start = _lastSuggestions.TokenStart;
            var len = _lastSuggestions.TokenLength;
            var prefix = (start >= 0 && start + len <= buf.Length) ? buf.Substring(start, len) : string.Empty;

            if (sel.Insert.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && sel.Insert.Length > prefix.Length)
            {
                GhostText.Text = $"{buf}{sel.Insert[prefix.Length..]}";
                return;
            }
        }

        GhostText.Text = !string.IsNullOrEmpty(_lastSuggestions.GhostHint)
            ? $"{buf}{_lastSuggestions.GhostHint}"
            : string.Empty;
    }

    private void RefreshSuggestions()
    {
        var buf = ChatInput.Text;
        var sug = SuggestionEngine.GetSuggestions(buf);
        _lastSuggestions = sug;

        if (sug.Items.Count > 0)
        {
            SuggestList.ItemsSource = sug.Items;
            SuggestList.SelectedIndex = 0;
            SuggestBox.Visibility = Visibility.Visible;
            MoreHint.Visibility = sug.Items.Count > 14 ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            SuggestList.ItemsSource = null;
            SuggestBox.Visibility = Visibility.Collapsed;
            MoreHint.Visibility = Visibility.Collapsed;
        }

        UpdateBrigadierHint();
        UpdateGhostHint();
    }

    private void HandleTabCompletion(bool reverse)
    {
        // Mode 1: Sudah dalam siklus Tab -> ganti token in-place ke kandidat berikutnya/sebelumnya
        if (_isCycling && _cycleItems.Count > 0)
        {
            _cycleIndex = reverse
                ? (_cycleIndex - 1 + _cycleItems.Count) % _cycleItems.Count
                : (_cycleIndex + 1) % _cycleItems.Count;

            var chosen = _cycleItems[_cycleIndex];
            var buf = ChatInput.Text;
            var safeStart = Math.Clamp(_cycleStart, 0, buf.Length);
            var safeEnd = Math.Clamp(_cycleEnd, safeStart, buf.Length);
            var newText = string.Concat(buf[..safeStart], chosen.Insert, buf[safeEnd..]);

            SetInputProgrammatically(newText, safeStart + chosen.Insert.Length);
            _cycleEnd = safeStart + chosen.Insert.Length;

            SuggestList.SelectedIndex = _cycleIndex;
            SuggestList.ScrollIntoView(chosen);
            UpdateBrigadierHint();
            UpdateGhostHint();
            return;
        }

        if (SuggestBox.Visibility != Visibility.Visible || SuggestList.Items.Count == 0)
        {
            return;
        }

        // Mode 2: Hanya 1 saran cocok -> langsung lengkapi + spasi agar argumen berikutnya muncul
        if (_lastSuggestions.Items.Count == 1)
        {
            var only = _lastSuggestions.Items[0];
            var newText = SuggestionEngine.ApplySuggestion(
                ChatInput.Text,
                _lastSuggestions.TokenStart,
                _lastSuggestions.TokenLength,
                only.Insert);

            ResetCycling();
            ChatInput.Text = newText;
            ChatInput.CaretIndex = newText.Length;
            ChatInput.Focus();
            return;
        }

        // Mode 3: Banyak saran -> mulai siklus Tab ala Minecraft Brigadier tanpa spasi akhir
        _isCycling = true;
        _cycleItems = _lastSuggestions.Items;
        var curSelected = SuggestList.SelectedIndex >= 0 ? SuggestList.SelectedIndex : 0;
        _cycleIndex = (reverse && curSelected == 0) ? _cycleItems.Count - 1 : curSelected;

        var firstChosen = _cycleItems[_cycleIndex];
        var currentBuf = ChatInput.Text;
        var tokStart = Math.Clamp(_lastSuggestions.TokenStart, 0, currentBuf.Length);
        var tokEnd = Math.Clamp(tokStart + _lastSuggestions.TokenLength, tokStart, currentBuf.Length);
        var replaced = string.Concat(currentBuf[..tokStart], firstChosen.Insert, currentBuf[tokEnd..]);

        _cycleStart = tokStart;
        _cycleEnd = tokStart + firstChosen.Insert.Length;

        SetInputProgrammatically(replaced, _cycleEnd);
        SuggestList.SelectedIndex = _cycleIndex;
        SuggestList.ScrollIntoView(firstChosen);
        UpdateBrigadierHint();
        UpdateGhostHint();
    }

    private void CompleteClickedSuggestion()
    {
        if (SuggestList.SelectedItem is not SuggestionItem item) return;

        if (_isCycling)
        {
            var tokLen = Math.Max(0, _cycleEnd - _cycleStart);
            var newText = SuggestionEngine.ApplySuggestion(ChatInput.Text, _cycleStart, tokLen, item.Insert);
            ResetCycling();
            ChatInput.Text = newText;
            ChatInput.CaretIndex = newText.Length;
            ChatInput.Focus();
            return;
        }

        var completed = SuggestionEngine.ApplySuggestion(
            ChatInput.Text,
            _lastSuggestions.TokenStart,
            _lastSuggestions.TokenLength,
            item.Insert);
        ResetCycling();
        ChatInput.Text = completed;
        ChatInput.CaretIndex = completed.Length;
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
                () => Dispatcher.BeginInvoke(() =>
                {
                    ChatLog.Document.Blocks.Clear();
                    _autoScroll = true;
                    JumpBottomBtn.Visibility = Visibility.Collapsed;
                }),
                () => Dispatcher.BeginInvoke(Close));
            await RefreshDeviceCountAsync();
        }
        finally
        {
            _isExecuting = false;
        }
    }

    private void ApplyDisplaySettings(bool save)
    {
        _settings.Normalize();

        UiScaleTransform.ScaleX = _settings.UiScale;
        UiScaleTransform.ScaleY = _settings.UiScale;
        BackdropLayer.Opacity = _settings.ChatOpacity;

        Resources["LogFontSize"] = _settings.FontSize;
        Resources["InputFontSize"] = _settings.FontSize + 0.5;
        Resources["SuggestFontSize"] = Math.Max(9.0, _settings.FontSize - 0.5);

        UpdateSettingsUiText();

        if (save)
        {
            _settings.Save();
        }
    }

    private static readonly SolidColorBrush JavaBtnDefaultBg = MakeFrozenBrush("#6E6E6E");
    private static readonly SolidColorBrush JavaBtnDefaultFg = MakeFrozenBrush("#FFFFFF");
    private static readonly SolidColorBrush JavaBtnActiveBg = MakeFrozenBrush("#3A6E3A");
    private static readonly SolidColorBrush JavaBtnActiveFg = MakeFrozenBrush("#55FF55");

    private static SolidColorBrush MakeFrozenBrush(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    private void UpdateSettingsUiText()
    {
        var scalePct = (int)Math.Round(_settings.UiScale * 100);
        var opacityPct = (int)Math.Round(_settings.ChatOpacity * 100);

        UiScaleValueText.Text = $"UI Scale: {scalePct}%";
        FontSizeValueText.Text = $"Font Size: {_settings.FontSize:0.#} pt";
        ChatOpacityValueText.Text = $"Chat Opacity: {opacityPct}%";

        UiScaleBar.Value = _settings.UiScale;
        FontSizeBar.Value = _settings.FontSize;
        ChatOpacityBar.Value = _settings.ChatOpacity;

        UiScaleDownBtn.IsEnabled = _settings.UiScale > AppSettings.MinUiScale + 0.001;
        UiScaleUpBtn.IsEnabled = _settings.UiScale < AppSettings.MaxUiScale - 0.001;
        FontSizeDownBtn.IsEnabled = _settings.FontSize > AppSettings.MinFontSize + 0.001;
        FontSizeUpBtn.IsEnabled = _settings.FontSize < AppSettings.MaxFontSize - 0.001;
        OpacityDownBtn.IsEnabled = _settings.ChatOpacity > AppSettings.MinChatOpacity + 0.001;
        OpacityUpBtn.IsEnabled = _settings.ChatOpacity < AppSettings.MaxChatOpacity - 0.001;

        SetJavaButtonActive(PresetSmallBtn, _settings.MatchesPreset(AppSettings.SmallUiScale, AppSettings.SmallFontSize));
        SetJavaButtonActive(PresetNormalBtn, _settings.MatchesPreset(AppSettings.DefaultUiScale, AppSettings.DefaultFontSize));
        SetJavaButtonActive(PresetLargeBtn, _settings.MatchesPreset(AppSettings.LargeUiScale, AppSettings.LargeFontSize));

        PinMenuBtn.Content = Topmost ? "Always On Top: ON" : "Always On Top: OFF";
        SetJavaButtonActive(PinMenuBtn, Topmost);
    }

    private static void SetJavaButtonActive(Button btn, bool isActive)
    {
        btn.Background = isActive ? JavaBtnActiveBg : JavaBtnDefaultBg;
        btn.Foreground = isActive ? JavaBtnActiveFg : JavaBtnDefaultFg;
    }

    private void ChangeUiScale(double delta)
    {
        _settings.UiScale = Math.Round(_settings.UiScale + delta, 1);
        ApplyDisplaySettings(save: true);
    }

    private void ChangeFontSize(double delta)
    {
        _settings.FontSize = Math.Round(_settings.FontSize + delta, 1);
        ApplyDisplaySettings(save: true);
    }

    private void ChangeChatOpacity(double delta)
    {
        _settings.ChatOpacity = Math.Round(_settings.ChatOpacity + delta, 2);
        ApplyDisplaySettings(save: true);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        if ((mods & ModifierKeys.Control) == 0 || (mods & ModifierKeys.Alt) != 0)
            return;

        var isShift = (mods & ModifierKeys.Shift) != 0;

        if (e.Key is Key.OemPlus or Key.Add)
        {
            if (isShift) ChangeUiScale(AppSettings.UiScaleStep);
            else ChangeFontSize(AppSettings.FontSizeStep);
            e.Handled = true;
        }
        else if (e.Key is Key.OemMinus or Key.Subtract)
        {
            if (isShift) ChangeUiScale(-AppSettings.UiScaleStep);
            else ChangeFontSize(-AppSettings.FontSizeStep);
            e.Handled = true;
        }
        else if (e.Key is Key.D0 or Key.NumPad0)
        {
            if (isShift) _settings.UiScale = AppSettings.DefaultUiScale;
            else _settings.FontSize = AppSettings.DefaultFontSize;
            ApplyDisplaySettings(save: true);
            e.Handled = true;
        }
    }

    private void ChatLog_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                ChangeUiScale(e.Delta > 0 ? AppSettings.UiScaleStep : -AppSettings.UiScaleStep);
            else
                ChangeFontSize(e.Delta > 0 ? AppSettings.FontSizeStep : -AppSettings.FontSizeStep);
            e.Handled = true;
            return;
        }

        ChatScroll.ScrollToVerticalOffset(ChatScroll.VerticalOffset - e.Delta);
        e.Handled = true;
    }

    private void HeaderBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
        }
        else if (e.LeftButton == MouseButtonState.Pressed)
        {
            if (_isMaximized)
            {
                var relPos = e.GetPosition(this);
                var ratioX = ActualWidth > 0 ? relPos.X / ActualWidth : 0.5;
                var screenPos = PointToScreen(relPos);
                var source = PresentationSource.FromVisual(this);
                var dipPos = source?.CompositionTarget?.TransformFromDevice.Transform(screenPos) ?? screenPos;

                RestoreFromMaximize();
                Left = dipPos.X - (Width * ratioX);
                Top = dipPos.Y - relPos.Y;
            }
            DragMove();
        }
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            if (!_isMaximized)
            {
                MaximizeToWorkArea();
            }
        }
    }

    private void ToggleMaximize()
    {
        if (_isMaximized)
        {
            RestoreFromMaximize();
        }
        else
        {
            MaximizeToWorkArea();
        }
    }

    private void MaximizeToWorkArea()
    {
        _restoreBounds = new Rect(Left, Top, Width, Height);
        var wa = GetCurrentMonitorWorkArea();
        ResizeMode = ResizeMode.NoResize;
        Left = wa.Left;
        Top = wa.Top;
        Width = wa.Width;
        Height = wa.Height;
        _isMaximized = true;
        MaxIcon.Visibility = Visibility.Collapsed;
        RestoreIcon.Visibility = Visibility.Visible;
        MaxBtn.ToolTip = "Restore Window";
    }

    private void RestoreFromMaximize()
    {
        ResizeMode = ResizeMode.CanResizeWithGrip;
        if (_restoreBounds.Width > 0 && _restoreBounds.Height > 0)
        {
            Left = _restoreBounds.Left;
            Top = _restoreBounds.Top;
            Width = _restoreBounds.Width;
            Height = _restoreBounds.Height;
        }
        _isMaximized = false;
        MaxIcon.Visibility = Visibility.Visible;
        RestoreIcon.Visibility = Visibility.Collapsed;
        MaxBtn.ToolTip = "Maximize Window";
    }

    private Rect GetCurrentMonitorWorkArea()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                var hMonitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
                if (hMonitor != IntPtr.Zero)
                {
                    var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
                    if (GetMonitorInfo(hMonitor, ref info))
                    {
                        var source = PresentationSource.FromVisual(this);
                        var transform = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                        var topLeft = transform.Transform(new Point(info.rcWork.left, info.rcWork.top));
                        var bottomRight = transform.Transform(new Point(info.rcWork.right, info.rcWork.bottom));
                        return new Rect(topLeft, bottomRight);
                    }
                }
            }
        }
        catch { }

        return SystemParameters.WorkArea;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public int cbSize;
        public Win32Rect rcMonitor;
        public Win32Rect rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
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

    private void SlashBtn_Click(object sender, RoutedEventArgs e)
    {
        ResetCycling();
        if (string.IsNullOrEmpty(ChatInput.Text))
        {
            ChatInput.Text = "/";
        }
        else if (!ChatInput.Text.StartsWith('/'))
        {
            ChatInput.Text = "/" + ChatInput.Text;
        }
        ChatInput.CaretIndex = ChatInput.Text.Length;
        ChatInput.Focus();
    }

    private void GearBtn_Click(object sender, RoutedEventArgs e)
    {
        UpdateSettingsUiText();
        SettingsPopup.IsOpen = !SettingsPopup.IsOpen;
    }

    private void DoneSettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        ChatInput.Focus();
    }

    private void UiScaleDownBtn_Click(object sender, RoutedEventArgs e) => ChangeUiScale(-AppSettings.UiScaleStep);

    private void UiScaleUpBtn_Click(object sender, RoutedEventArgs e) => ChangeUiScale(AppSettings.UiScaleStep);

    private void FontSizeDownBtn_Click(object sender, RoutedEventArgs e) => ChangeFontSize(-AppSettings.FontSizeStep);

    private void FontSizeUpBtn_Click(object sender, RoutedEventArgs e) => ChangeFontSize(AppSettings.FontSizeStep);

    private void OpacityDownBtn_Click(object sender, RoutedEventArgs e) => ChangeChatOpacity(-AppSettings.ChatOpacityStep);

    private void OpacityUpBtn_Click(object sender, RoutedEventArgs e) => ChangeChatOpacity(AppSettings.ChatOpacityStep);

    private void PresetSmallBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.ApplyPreset(AppSettings.SmallUiScale, AppSettings.SmallFontSize);
        ApplyDisplaySettings(save: true);
    }

    private void PresetNormalBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.ApplyPreset(AppSettings.DefaultUiScale, AppSettings.DefaultFontSize);
        ApplyDisplaySettings(save: true);
    }

    private void PresetLargeBtn_Click(object sender, RoutedEventArgs e)
    {
        _settings.ApplyPreset(AppSettings.LargeUiScale, AppSettings.LargeFontSize);
        ApplyDisplaySettings(save: true);
    }

    private void PinMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        _settings.AlwaysOnTop = Topmost;
        _settings.Save();
        UpdateSettingsUiText();
        SettingsPopup.IsOpen = false;
        ChatInput.Focus();
    }

    private async void DevListMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        await ExecuteInputAsync("/dev list");
        ChatInput.Focus();
    }

    private async void DevPathMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        await ExecuteInputAsync("/dev path");
        ChatInput.Focus();
    }

    private void ClearMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        ChatLog.Document.Blocks.Clear();
        _autoScroll = true;
        JumpBottomBtn.Visibility = Visibility.Collapsed;
        ChatInput.Focus();
    }

    private void CopyLogMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        SettingsPopup.IsOpen = false;
        var text = new TextRange(ChatLog.Document.ContentStart, ChatLog.Document.ContentEnd).Text.TrimEnd();
        if (!string.IsNullOrEmpty(text))
        {
            Clipboard.SetText(text);
            Emit(ChatLine.Single("[Chat] Seluruh log disalin ke clipboard.", ChatColor.Cyan));
        }
        ChatInput.Focus();
    }

    private void ChatScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        var atBottom = ChatScroll.ScrollableHeight <= 0 || ChatScroll.VerticalOffset >= ChatScroll.ScrollableHeight - 24;
        _autoScroll = atBottom;
        JumpBottomBtn.Visibility = atBottom ? Visibility.Collapsed : Visibility.Visible;
    }

    private void JumpBottomBtn_Click(object sender, RoutedEventArgs e)
    {
        _autoScroll = true;
        ChatScroll.ScrollToEnd();
        JumpBottomBtn.Visibility = Visibility.Collapsed;
        ChatInput.Focus();
    }

    private void ClearInputBtn_Click(object sender, RoutedEventArgs e)
    {
        ResetCycling();
        ChatInput.Text = string.Empty;
        ChatInput.Focus();
    }

    private async void SendBtn_Click(object sender, RoutedEventArgs e)
    {
        var line = ChatInput.Text;
        ResetCycling();
        ChatInput.Text = string.Empty;
        ChatInput.Focus();
        await ExecuteInputAsync(line);
    }

    private void MinBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxBtn_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

    private void ChatInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateInputEmptyState();
        if (_isProgrammaticEdit) return;
        ResetCycling();
        RefreshSuggestions();
    }

    private void SuggestList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => CompleteClickedSuggestion();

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
            {
                var reverse = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                if (_isCycling || (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0))
                {
                    HandleTabCompletion(reverse);
                }
                e.Handled = true;
                break;
            }

            case Key.Up:
                if (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0)
                {
                    var idx = SuggestList.SelectedIndex;
                    var nextIdx = idx <= 0 ? SuggestList.Items.Count - 1 : idx - 1;
                    SuggestList.SelectedIndex = nextIdx;
                    SuggestList.ScrollIntoView(SuggestList.SelectedItem);
                    if (_isCycling && nextIdx < _cycleItems.Count)
                    {
                        _cycleIndex = nextIdx;
                        var buf = ChatInput.Text;
                        var s = Math.Clamp(_cycleStart, 0, buf.Length);
                        var en = Math.Clamp(_cycleEnd, s, buf.Length);
                        var ins = _cycleItems[_cycleIndex].Insert;
                        SetInputProgrammatically(string.Concat(buf[..s], ins, buf[en..]), s + ins.Length);
                        _cycleEnd = s + ins.Length;
                    }
                    UpdateBrigadierHint();
                    UpdateGhostHint();
                    e.Handled = true;
                }
                else if (_history.Count > 0)
                {
                    if (_historyIndex > 0) _historyIndex--;
                    ResetCycling();
                    ChatInput.Text = _history[_historyIndex];
                    ChatInput.CaretIndex = ChatInput.Text.Length;
                    e.Handled = true;
                }
                break;

            case Key.Down:
                if (SuggestBox.Visibility == Visibility.Visible && SuggestList.Items.Count > 0)
                {
                    var nextIdx = (SuggestList.SelectedIndex + 1) % SuggestList.Items.Count;
                    SuggestList.SelectedIndex = nextIdx;
                    SuggestList.ScrollIntoView(SuggestList.SelectedItem);
                    if (_isCycling && nextIdx < _cycleItems.Count)
                    {
                        _cycleIndex = nextIdx;
                        var buf = ChatInput.Text;
                        var s = Math.Clamp(_cycleStart, 0, buf.Length);
                        var en = Math.Clamp(_cycleEnd, s, buf.Length);
                        var ins = _cycleItems[_cycleIndex].Insert;
                        SetInputProgrammatically(string.Concat(buf[..s], ins, buf[en..]), s + ins.Length);
                        _cycleEnd = s + ins.Length;
                    }
                    UpdateBrigadierHint();
                    UpdateGhostHint();
                    e.Handled = true;
                }
                else if (_history.Count > 0)
                {
                    ResetCycling();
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
                ResetCycling();
                ChatInput.Text = string.Empty;
                e.Handled = true;
                await ExecuteInputAsync(line);
                break;
            }

            case Key.Escape:
                ResetCycling();
                if (SettingsPopup.IsOpen)
                {
                    SettingsPopup.IsOpen = false;
                }
                else if (ChatInput.Text.Length > 0)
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
