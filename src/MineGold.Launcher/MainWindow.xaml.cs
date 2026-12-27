using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using MineGold.Core.Config;
using MineGold.Core.Models;
using MineGold.Core.Services;
using MineGold.Launcher.Services;

namespace MineGold.Launcher;

public partial class MainWindow : Window
{
    private readonly ProfileStorage _profile = new();
    private readonly ModSyncService _modSync = new();
    private readonly ServerStatusService _status = new();
    private readonly UpdateCheckService _updateCheck = new();
    private readonly LaunchService _launch;
    private readonly ThemeService _theme = new();

    private CancellationTokenSource? _launchCts;
    private string? _updateUrl;
    private bool _moddedSelected = true;

    // Easing shared across all micro-animations
    private static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    public MainWindow()
    {
        InitializeComponent();
        _launch = new LaunchService(_profile);

        _currentPage = ServersPage;
        VersionLabel.Text = $"v{UpdateCheckService.CurrentVersion}";

        var firstServer = ServerConfig.Servers[0];
        ServerTitleLabel.Text = firstServer.Name;
        ServerAddrLabel.Text = $"{firstServer.Host} · {firstServer.Port}";

        LoadLogo();

        // Apply saved theme before window is visible
        _theme.ApplyById(_profile.ThemeId);

        // First launch: ask for nick
        if (_profile.Username == "Player")
        {
            var setup = new NickSetupWindow();
            if (setup.ShowDialog() == true)
                _profile.Username = setup.ResultNick;
        }

        LoadProfile();
        BuildThemeSwatches();
        SyncAccentBoxes();

        _ = RefreshServerStatusAsync();
        _ = CheckForUpdatesAsync();
    }

    private void LoadLogo()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/logo.png");
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.DecodePixelWidth = 168;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            LogoImage.Source = bmp;
        }
        catch { }
    }

    private void LoadProfile()
    {
        UserNameLabel.Text = _profile.Username;
        AvatarInitials.Text = _profile.Username.Length > 0 ? _profile.Username[0].ToString().ToUpper() : "P";
        NickBox.Text = _profile.Username;
        RamSlider.Maximum = MineGold.Core.Services.SystemRam.TotalMb;
        RamSlider.Value = Math.Min(_profile.RamMb, MineGold.Core.Services.SystemRam.TotalMb);
        RamLabel.Text = $"{_profile.RamMb} МБ";
        JavaArgsBox.Text = _profile.JavaArgs;
    }

    // ─── Animation helpers ──────────────────────────────────────────────────────

    private static void Fade(UIElement el, double from, double to, int ms = 160)
    {
        var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease };
        el.BeginAnimation(OpacityProperty, a);
    }

    private static void SlideX(TranslateTransform t, double from, double to, int ms = 200)
    {
        var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Ease };
        t.BeginAnimation(TranslateTransform.XProperty, a);
    }

    // ─── Server status ──────────────────────────────────────────────────────────

    private async Task RefreshServerStatusAsync()
    {
        var server = ServerConfig.Servers[0];
        var s = await _status.PingAsync(server.Host, server.Port);

        Dispatcher.Invoke(() =>
        {
            ServerStatus.Text = s.Online ? "Онлайн" : "Офлайн";
            ServerStatus.Foreground = s.Online
                ? new SolidColorBrush(Color.FromRgb(0x38, 0x84, 0x4A))
                : new SolidColorBrush(Color.FromRgb(0x6A, 0x30, 0x30));
            ServerPlayers.Text = s.Online ? $"{s.Players} / {s.MaxPlayers}" : "";
            ModdedPlayBtn.IsEnabled = true;
            VanillaPlayBtn.IsEnabled = true;
        });
    }

    // ─── Toggle ─────────────────────────────────────────────────────────────────

    private void ModdedToggle_Click(object sender, MouseButtonEventArgs e)
    {
        if (_moddedSelected) return;
        _moddedSelected = true;
        AnimateToggleSwitch(activateModded: true);
    }

    private void VanillaToggle_Click(object sender, MouseButtonEventArgs e)
    {
        if (!_moddedSelected) return;
        _moddedSelected = false;
        AnimateToggleSwitch(activateModded: false);
    }

    private void AnimateToggleSwitch(bool activateModded)
    {
        const int toggleMs = 160;
        const int slideMs  = 200;
        const double slideAmt = 28;

        // Toggle button opacity
        Fade(ModdedToggleOpt, ModdedToggleOpt.Opacity, activateModded ? 1.0 : 0.38, toggleMs);
        Fade(VanillaToggleOpt, VanillaToggleOpt.Opacity, activateModded ? 0.38 : 1.0, toggleMs);

        if (activateModded)
        {
            // Show modded: slide in from left
            ModdedSlide.X = -slideAmt;
            ModdedContent.Opacity = 0;
            ModdedContent.Visibility = Visibility.Visible;

            Fade(VanillaContent, 1, 0, 100);
            SlideX(ModdedSlide, -slideAmt, 0, slideMs);
            Fade(ModdedContent, 0, 1, slideMs);

            // Hide vanilla after fade-out
            var timer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(110) };
            timer.Tick += (_, _) => { VanillaContent.Visibility = Visibility.Collapsed; timer.Stop(); };
            timer.Start();
        }
        else
        {
            // Show vanilla: slide in from right
            VanillaSlide.X = slideAmt;
            VanillaContent.Opacity = 0;
            VanillaContent.Visibility = Visibility.Visible;

            Fade(ModdedContent, 1, 0, 100);
            SlideX(VanillaSlide, slideAmt, 0, slideMs);
            Fade(VanillaContent, 0, 1, slideMs);

            var timer = new System.Windows.Threading.DispatcherTimer
                { Interval = TimeSpan.FromMilliseconds(110) };
            timer.Tick += (_, _) => { ModdedContent.Visibility = Visibility.Collapsed; timer.Stop(); };
            timer.Start();
        }
    }

    // ─── Update banner ───────────────────────────────────────────────────────────

    private async Task CheckForUpdatesAsync()
    {
        var update = await _updateCheck.CheckAsync();
        if (update is null) return;

        Dispatcher.Invoke(() =>
        {
            _updateUrl = update.DownloadUrl;
            UpdateBannerText.Text = $"Доступно обновление лаунчера: v{update.Version}";
            UpdateBanner.Visibility = Visibility.Visible;
            Fade(UpdateBanner, 0, 1, 300);
        });
    }

    private async void UpdateDownload_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_updateUrl)) return;

        UpdateDownloadBtn.IsEnabled = false;
        UpdateBannerText.Text = "Скачиваю обновление...";

        try
        {
            var progress = new Progress<int>(pct =>
                Dispatcher.Invoke(() => UpdateBannerText.Text = $"Скачиваю обновление... {pct}%"));

            await _updateCheck.ApplyUpdateAsync(_updateUrl, progress);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            UpdateBannerText.Text = "Ошибка загрузки обновления";
            UpdateDownloadBtn.IsEnabled = true;
            MessageBox.Show(ex.Message, "MineGold — Ошибка обновления", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ─── Navigation ─────────────────────────────────────────────────────────────

    private UIElement? _currentPage;

    private async Task ShowPageAnimated(UIElement target)
    {
        if (_currentPage == target) return;

        const int outMs = 120;
        const int inMs  = 180;

        // Fade out current page
        if (_currentPage != null)
        {
            var cur = _currentPage;
            Fade(cur, 1, 0, outMs);
            await Task.Delay(outMs);
            cur.Visibility = Visibility.Collapsed;
            cur.Opacity = 1;
        }

        // Fade in new page
        target.Opacity = 0;
        target.Visibility = Visibility.Visible;
        Fade(target, 0, 1, inMs);
        _currentPage = target;
    }

    private void SetActiveNav(Button active)
    {
        NavServers.Style = (Style)FindResource("NavButton");
        NavProfile.Style = (Style)FindResource("NavButton");
        NavSettings.Style = (Style)FindResource("NavButton");
        active.Style = (Style)FindResource("NavButtonActive");
    }

    private void NavServers_Click(object sender, RoutedEventArgs e) { _ = ShowPageAnimated(ServersPage); SetActiveNav(NavServers); }
    private void NavProfile_Click(object sender, RoutedEventArgs e)  { _ = ShowPageAnimated(ProfilePage); SetActiveNav(NavProfile); }
    private void NavSettings_Click(object sender, RoutedEventArgs e) { _ = ShowPageAnimated(SettingsPage); SetActiveNav(NavSettings); }

    // ─── Play ────────────────────────────────────────────────────────────────────

    private async void ModdedPlay_Click(object sender, RoutedEventArgs e) =>
        await StartLaunchAsync(ServerConfig.Servers[0]);

    private async void VanillaPlay_Click(object sender, RoutedEventArgs e) =>
        await StartLaunchAsync(ServerConfig.Servers[1]);

    private async Task StartLaunchAsync(ServerProfile server)
    {
        if (string.IsNullOrWhiteSpace(_profile.Username))
        {
            MessageBox.Show("Укажи никнейм на вкладке Профиль", "MineGold", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _launchCts?.Cancel();
        _launchCts = new CancellationTokenSource();
        var ct = _launchCts.Token;

        SetStatusBar(true, "Подготовка...", 0, 1, "");
        ModdedPlayBtn.IsEnabled = false;
        VanillaPlayBtn.IsEnabled = false;

        try
        {
            if (server.ModManifestUrl != null)
            {
                SetStatusBar(true, "Синхронизация модов...", 0, 1, "");
                var syncProgress = new Progress<SyncProgress>(p =>
                    Dispatcher.Invoke(() =>
                        SetStatusBar(true, $"Скачиваю {p.FileName}", p.Done, p.Total, $"{p.Done} / {p.Total}")));

                await _modSync.SyncAsync(server, syncProgress, ct);
            }

            SetStatusBar(true, "Запускаю Minecraft...", 0, 0, "");
            var launchProgress = new Progress<string>(msg =>
                Dispatcher.Invoke(() => StatusLabel.Text = msg));

            await _launch.LaunchAsync(server, launchProgress, ct);
            SetStatusBar(false, "Minecraft запущен", 1, 1, "");
        }
        catch (OperationCanceledException) { SetStatusBar(false, "Отменено", 1, 1, ""); }
        catch (Exception ex)
        {
            SetStatusBar(false, "Ошибка запуска", 1, 1, "");
            MessageBox.Show(ex.ToString(), "MineGold — Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            ModdedPlayBtn.IsEnabled = true;
            VanillaPlayBtn.IsEnabled = true;
        }
    }

    private void SetStatusBar(bool busy, string label, double value, double max, string count)
    {
        SyncIcon.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        SyncBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        SyncCountLabel.Visibility = busy && count != "" ? Visibility.Visible : Visibility.Collapsed;
        StatusLabel.Text = label;
        SyncBar.IsIndeterminate = max == 0;
        if (max > 0) { SyncBar.Maximum = max; SyncBar.Value = value; }
        SyncCountLabel.Text = count;
    }

    private void MapBtn_Click(object sender, RoutedEventArgs e)
    {
        var url = ServerConfig.Servers[1].MapUrl;
        if (url != null)
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    // ─── Profile / Settings ──────────────────────────────────────────────────────

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        _profile.Username = NickBox.Text.Trim();
        UserNameLabel.Text = _profile.Username;
        AvatarInitials.Text = _profile.Username.Length > 0 ? _profile.Username[0].ToString().ToUpper() : "P";
        StatusLabel.Text = "Профиль сохранён";
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        _profile.RamMb = (int)RamSlider.Value;
        _profile.JavaArgs = JavaArgsBox.Text.Trim();
        StatusLabel.Text = "Настройки сохранены";
    }

    private void RamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        RamLabel.Text = $"{(int)e.NewValue} МБ";

    // ─── Theme ──────────────────────────────────────────────────────────────────

    private void ApplyThemeAnimated(MineGold.Core.Models.ThemePreset preset)
    {
        var fadeIn = new DoubleAnimation(0, 0.45, TimeSpan.FromMilliseconds(130))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        fadeIn.Completed += (_, _) =>
        {
            _theme.Apply(preset);
            BuildThemeSwatches();
            SyncAccentBoxes();
            var fadeOut = new DoubleAnimation(0.45, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            ThemeOverlay.BeginAnimation(OpacityProperty, fadeOut);
        };
        ThemeOverlay.BeginAnimation(OpacityProperty, fadeIn);
    }

    private void BuildThemeSwatches()
    {
        ThemeSwatchPanel.Children.Clear();
        foreach (var preset in _theme.All)
            ThemeSwatchPanel.Children.Add(MakeSwatch(preset));
    }

    private Border MakeSwatch(MineGold.Core.Models.ThemePreset preset)
    {
        var isActive = preset.Id == _theme.Current.Id;
        var bg  = ParseHex(preset.BgBase);
        var acc = ParseHex(preset.Accent);
        var a2  = ParseHex(preset.Accent2);

        var dots = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 7),
        };
        dots.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(acc), Margin = new Thickness(0, 0, 3, 0) });
        dots.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(a2) });

        var nameBlock = new TextBlock
        {
            Text = preset.Name, FontSize = 9, FontFamily = new FontFamily("Segoe UI"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(3, 7, 3, 0),
            Foreground = new SolidColorBrush(ParseHex(preset.TextSecondary)),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var inner = new Grid();
        inner.Children.Add(nameBlock);
        inner.Children.Add(dots);

        var card = new Border
        {
            Width = 58, Height = 56, CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 0, 8, 8),
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(bg),
            BorderThickness = new Thickness(isActive ? 2 : 1),
            BorderBrush = new SolidColorBrush(isActive
                ? acc
                : Color.FromArgb(0x50, acc.R, acc.G, acc.B)),
            Child = inner,
            ToolTip = preset.Name,
        };

        card.MouseLeftButtonUp += (_, _) =>
        {
            ApplyThemeAnimated(preset);
            _profile.ThemeId = preset.Id;
        };
        card.MouseEnter += (_, _) => card.Opacity = 0.80;
        card.MouseLeave += (_, _) => card.Opacity = 1.0;

        return card;
    }

    private static Color ParseHex(string hex)
    {
        hex = hex.TrimStart('#');
        return hex.Length >= 6
            ? Color.FromRgb(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16))
            : Colors.Gray;
    }

    private void SyncAccentBoxes()
    {
        var c = _theme.Current;
        _suppressAccentChange = true;
        AccentHexBox.Text  = c.Accent;
        Accent2HexBox.Text = c.Accent2;
        BgHexBox.Text      = c.BgBase;
        _suppressAccentChange = false;
    }

    private bool _suppressAccentChange;

    private void AccentHexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(AccentHexBox.Text, AccentPreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            copy.Accent    = hex;
            copy.AccentGlow = LightenHex(hex, 40);
            copy.AccentDim  = DarkenHex(hex, 60);
            _theme.Apply(copy);
        });
    }

    private void Accent2HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(Accent2HexBox.Text, Accent2PreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            copy.Accent2     = hex;
            copy.Accent2Glow = LightenHex(hex, 30);
            copy.Accent2Dim  = DarkenHex(hex, 60);
            _theme.Apply(copy);
        });
    }

    private void BgHexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(BgHexBox.Text, BgPreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            // Derive bg variants by offsetting from base
            var (r, g, b) = HexComponents(hex);
            copy.BgBase    = hex;
            copy.BgSidebar = OffsetHex(r - 4, g - 4, b - 4);
            copy.BgSurface = OffsetHex(r + 5, g + 5, b + 5);
            copy.BgCard    = OffsetHex(r + 5, g + 5, b + 5);
            copy.BgInput   = copy.BgSurface;
            copy.BorderSubtle = OffsetHex(r + 13, g + 14, b + 22);
            copy.BorderMedium = OffsetHex(r + 25, g + 28, b + 43);
            copy.NavSelected  = OffsetHex(r + 9, g + 10, b + 18);
            _theme.Apply(copy);
        });
    }

    private static void ApplyHexChange(string raw, Border preview, Action<string> apply)
    {
        var hex = raw.Trim();
        if (hex.Length < 6) return;
        if (!hex.StartsWith('#')) hex = "#" + hex;
        if (hex.Length != 7) return;
        try
        {
            preview.Background = new SolidColorBrush(ParseHex(hex));
            apply(hex);
        }
        catch { }
    }

    private void PickAccent1_Click(object sender, RoutedEventArgs e) =>
        PickColor(AccentHexBox, AccentPreviewBorder);

    private void PickAccent2_Click(object sender, RoutedEventArgs e) =>
        PickColor(Accent2HexBox, Accent2PreviewBorder);

    private void PickBg_Click(object sender, RoutedEventArgs e) =>
        PickColor(BgHexBox, BgPreviewBorder);

    // ── Win32 CHOOSECOLOR dialog (no WinForms dependency) ────────────────────

    [StructLayout(LayoutKind.Sequential)]
    private struct CHOOSECOLOR
    {
        public int    lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public int    rgbResult;
        public IntPtr lpCustColors;
        public int    Flags;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public IntPtr lpTemplateName;
    }

    [DllImport("comdlg32.dll")] private static extern bool ChooseColor(ref CHOOSECOLOR cc);
    [DllImport("user32.dll")]   private static extern IntPtr GetForegroundWindow();

    private static readonly int[] _customColors = new int[16];

    private void PickColor(TextBox hexBox, Border preview)
    {
        var current = Colors.Gray;
        try { current = ParseHex(hexBox.Text.Trim()); } catch { }

        var initColor = (current.B << 16) | (current.G << 8) | current.R; // BGR

        var handle = GCHandle.Alloc(_customColors, GCHandleType.Pinned);
        try
        {
            var cc = new CHOOSECOLOR
            {
                lStructSize  = Marshal.SizeOf<CHOOSECOLOR>(),
                hwndOwner    = new System.Windows.Interop.WindowInteropHelper(this).Handle,
                rgbResult    = initColor,
                lpCustColors = handle.AddrOfPinnedObject(),
                Flags        = 0x00000003, // CC_RGBINIT | CC_FULLOPEN
            };
            if (ChooseColor(ref cc))
            {
                var r = (byte)(cc.rgbResult & 0xFF);
                var g = (byte)((cc.rgbResult >> 8) & 0xFF);
                var b = (byte)((cc.rgbResult >> 16) & 0xFF);
                hexBox.Text = $"#{r:X2}{g:X2}{b:X2}";
            }
        }
        finally { handle.Free(); }
    }

    private static (int r, int g, int b) HexComponents(string hex)
    {
        var c = ParseHex(hex);
        return (c.R, c.G, c.B);
    }

    private static string OffsetHex(int r, int g, int b) =>
        $"#{Clamp(r):X2}{Clamp(g):X2}{Clamp(b):X2}";

    private void SaveCustomPreset_Click(object sender, RoutedEventArgs e)
    {
        var name = CustomPresetNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name)) return;

        var preset = ShallowCopy(_theme.Current);
        preset.Id      = "custom-" + Guid.NewGuid().ToString("N")[..8];
        preset.Name    = name;
        preset.BuiltIn = false;
        _theme.SaveCustom(preset);
        _profile.ThemeId = preset.Id;
        CustomPresetNameBox.Text = "";
        BuildThemeSwatches();
        StatusLabel.Text = $"Пресет «{name}» сохранён";
    }

    private static MineGold.Core.Models.ThemePreset ShallowCopy(MineGold.Core.Models.ThemePreset src) =>
        new()
        {
            Id = src.Id, Name = src.Name, BuiltIn = src.BuiltIn,
            BgBase = src.BgBase, BgSurface = src.BgSurface,
            BgSidebar = src.BgSidebar, BgInput = src.BgInput, BgCard = src.BgCard,
            Accent = src.Accent, AccentDim = src.AccentDim,
            AccentGlow = src.AccentGlow, AccentText = src.AccentText,
            Accent2 = src.Accent2, Accent2Dim = src.Accent2Dim,
            Accent2Glow = src.Accent2Glow, Accent2Text = src.Accent2Text,
            TextPrimary = src.TextPrimary, TextSecondary = src.TextSecondary,
            TextMuted = src.TextMuted, TextDim = src.TextDim,
            BorderSubtle = src.BorderSubtle, BorderMedium = src.BorderMedium,
            NavSelected = src.NavSelected,
        };

    private static string LightenHex(string hex, int amount)
    {
        var c = ParseHex(hex);
        return $"#{Clamp(c.R + amount):X2}{Clamp(c.G + amount):X2}{Clamp(c.B + amount):X2}";
    }

    private static string DarkenHex(string hex, int amount)
    {
        var c = ParseHex(hex);
        return $"#{Clamp(c.R - amount):X2}{Clamp(c.G - amount):X2}{Clamp(c.B - amount):X2}";
    }

    private static int Clamp(int v) => Math.Clamp(v, 0, 255);

    private void EditName_Click(object sender, MouseButtonEventArgs e)
    {
        _ = ShowPageAnimated(ProfilePage);
        SetActiveNav(NavProfile);
        NickBox.Focus();
    }

    // ─── Window chrome ───────────────────────────────────────────────────────────

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();
    private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();
    private void MinimizeBtn_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeBtn_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        MaxBtn.Content = WindowState == WindowState.Maximized ? "" : "";
        MaxBtn.ToolTip = WindowState == WindowState.Maximized ? "Восстановить" : "Развернуть";
    }
}
