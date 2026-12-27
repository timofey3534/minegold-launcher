using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using MineGold.Avalonia.Services;
using MineGold.Core.Config;
using MineGold.Core.Models;
using MineGold.Core.Services;
using System.Diagnostics;

namespace MineGold.Avalonia;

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
    private Control? _currentPage;
    private bool _suppressAccentChange;

    public MainWindow()
    {
        InitializeComponent();
        _launch = new LaunchService(_profile);

        _theme.ApplyById(_profile.ThemeId);
        LoadLogo();
        LoadProfile();
        BuildThemeSwatches();
        SyncAccentBoxes();

        _currentPage = ServersPage;
        VersionLabel.Text = $"v{UpdateCheckService.CurrentVersion}";
        var s0 = ServerConfig.Servers[0];
        ServerTitleLabel.Text = s0.Name;
        ServerAddrLabel.Text = $"{s0.Host} · {s0.Port}";

        Opened += OnOpened;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        if (_profile.Username == "Player")
        {
            var setup = new NickSetupWindow();
            if (await setup.ShowDialog<bool>(this))
            {
                _profile.Username = setup.ResultNick;
                LoadProfile();
            }
        }
        _ = RefreshServerStatusAsync();
        _ = CheckForUpdatesAsync();
    }

    // ─── Хром окна ──────────────────────────────────────────────────────

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && WindowState == WindowState.Normal)
            BeginMoveDrag(e);
    }

    private void MinimizeBtn_Click(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaximizeBtn_Click(object? sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal : WindowState.Maximized;
        ToolTip.SetTip(MaxBtn, WindowState == WindowState.Maximized
            ? "Восстановить" : "Развернуть");
    }

    private void CloseBtn_Click(object? sender, RoutedEventArgs e) => Close();

    // ─── Навигация ──────────────────────────────────────────────────────

    private void NavServers_Click(object? sender, RoutedEventArgs e)
    {
        _ = ShowPageAnimated(ServersPage);
        SetActiveNav(NavServers);
    }

    private void NavProfile_Click(object? sender, RoutedEventArgs e)
    {
        _ = ShowPageAnimated(ProfilePage);
        SetActiveNav(NavProfile);
    }

    private void NavSettings_Click(object? sender, RoutedEventArgs e)
    {
        _ = ShowPageAnimated(SettingsPage);
        SetActiveNav(NavSettings);
    }

    private void SetActiveNav(Button active)
    {
        foreach (var b in new[] { NavServers, NavProfile, NavSettings })
        {
            b.Classes.Remove("navactive");
            if (!b.Classes.Contains("nav")) b.Classes.Add("nav");
        }
        active.Classes.Remove("nav");
        if (!active.Classes.Contains("navactive")) active.Classes.Add("navactive");
    }

    private async Task ShowPageAnimated(Control target)
    {
        if (_currentPage == target) return;
        var prev = _currentPage;
        _currentPage = target;
        if (prev != null)
        {
            await Fade(prev, 1, 0, 120);
            prev.IsVisible = false;
            prev.Opacity = 1;
        }
        target.IsVisible = true;
        await Fade(target, 0, 1, 180);
    }

    private static async Task Fade(Visual el, double from, double to, int ms)
    {
        var anim = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(ms),
            FillMode = FillMode.Both,
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters = { new Setter(Visual.OpacityProperty, from) },
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters = { new Setter(Visual.OpacityProperty, to) },
                },
            },
        };
        await anim.RunAsync(el);
    }

    private void EditName_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _ = ShowPageAnimated(ProfilePage);
        SetActiveNav(NavProfile);
        NickBox.Focus();
    }

    // ─── Тоггл Modded/Vanilla ───────────────────────────────────────────

    private void ModdedToggle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_moddedSelected) return;
        _moddedSelected = true;
        _ = AnimateToggleSwitch(true);
    }

    private void VanillaToggle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_moddedSelected) return;
        _moddedSelected = false;
        _ = AnimateToggleSwitch(false);
    }

    private async Task AnimateToggleSwitch(bool modded)
    {
        ModdedToggleOpt.Opacity = modded ? 1.0 : 0.38;
        VanillaToggleOpt.Opacity = modded ? 0.38 : 1.0;
        var show = modded ? (Control)ModdedContent : VanillaContent;
        var hide = modded ? (Control)VanillaContent : ModdedContent;
        show.IsVisible = true;
        await Fade(show, 0, 1, 200);
        await Fade(hide, 1, 0, 100);
        hide.IsVisible = false;
        hide.Opacity = 1;
    }

    // ─── Статус сервера и обновление ────────────────────────────────────

    private async Task RefreshServerStatusAsync()
    {
        var server = ServerConfig.Servers[0];
        var s = await _status.PingAsync(server.Host, server.Port);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            ServerStatus.Text = s.Online ? "Онлайн" : "Офлайн";
            ServerStatus.Foreground = new SolidColorBrush(
                s.Online ? Color.Parse("#38844A") : Color.Parse("#6A3030"));
            ServerPlayers.Text = s.Online ? $"{s.Players} / {s.MaxPlayers}" : "";
            ModdedPlayBtn.IsEnabled = true;
            VanillaPlayBtn.IsEnabled = true;
        });
    }

    private async Task CheckForUpdatesAsync()
    {
        var update = await _updateCheck.CheckAsync();
        if (update == null) return;
        var url = !OperatingSystem.IsWindows() && update.LinuxDownloadUrl != null
            ? update.LinuxDownloadUrl : update.DownloadUrl;
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            _updateUrl = url;
            UpdateBannerText.Text = $"Доступно обновление лаунчера: v{update.Version}";
            UpdateBanner.IsVisible = true;
            await Fade(UpdateBanner, 0, 1, 300);
        });
    }

    private async void UpdateDownload_Click(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_updateUrl)) return;
        UpdateDownloadBtn.IsEnabled = false;
        UpdateBannerText.Text = "Скачиваю обновление...";
        try
        {
            var progress = new Progress<int>(pct =>
                UpdateBannerText.Text = $"Скачиваю обновление... {pct}%");
            await _updateCheck.ApplyUpdateAsync(_updateUrl, progress);
            ((App)Application.Current!).Shutdown();
        }
        catch (Exception ex)
        {
            UpdateBannerText.Text = "Ошибка загрузки обновления";
            UpdateDownloadBtn.IsEnabled = true;
            await Dialogs.ShowAsync(this, "MineGold — Ошибка обновления", ex.Message);
        }
    }

    // ─── Запуск ─────────────────────────────────────────────────────────

    private void ModdedPlay_Click(object? sender, RoutedEventArgs e) =>
        _ = StartLaunchAsync(ServerConfig.Servers[0]);

    private void VanillaPlay_Click(object? sender, RoutedEventArgs e) =>
        _ = StartLaunchAsync(ServerConfig.Servers[1]);

    private void MapBtn_Click(object? sender, RoutedEventArgs e)
    {
        var url = ServerConfig.Servers[1].MapUrl;
        if (url == null) return;
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else
                Process.Start("xdg-open", url);
        }
        catch { }
    }

    private async Task StartLaunchAsync(ServerProfile server)
    {
        if (string.IsNullOrWhiteSpace(_profile.Username))
        {
            await Dialogs.ShowAsync(this, "MineGold", "Укажи никнейм на вкладке Профиль");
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
                    SetStatusBar(true, $"Скачиваю {p.FileName}", p.Done, p.Total,
                        $"{p.Done} / {p.Total}"));
                await _modSync.SyncAsync(server, syncProgress, ct);
            }

            SetStatusBar(true, "Запускаю Minecraft...", 0, 0, "");
            var launchProgress = new Progress<string>(msg => StatusLabel.Text = msg);
            await _launch.LaunchAsync(server, launchProgress, ct);
            SetStatusBar(false, "Minecraft запущен", 1, 1, "");
        }
        catch (OperationCanceledException)
        {
            SetStatusBar(false, "Отменено", 1, 1, "");
        }
        catch (Exception ex)
        {
            SetStatusBar(false, "Ошибка запуска", 1, 1, "");
            await Dialogs.ShowAsync(this, "MineGold — Ошибка", ex.ToString());
        }
        finally
        {
            ModdedPlayBtn.IsEnabled = true;
            VanillaPlayBtn.IsEnabled = true;
        }
    }

    private void SetStatusBar(bool busy, string label, double value, double max, string count)
    {
        SyncIcon.IsVisible = busy;
        SyncBar.IsVisible = busy;
        SyncCountLabel.IsVisible = busy && count != "";
        StatusLabel.Text = label;
        SyncBar.IsIndeterminate = max == 0;
        if (max > 0)
        {
            SyncBar.Maximum = max;
            SyncBar.Value = value;
        }
        SyncCountLabel.Text = count;
    }

    // ─── Профиль и настройки ────────────────────────────────────────────

    private void LoadLogo()
    {
        try
        {
            using var s = AssetLoader.Open(new Uri("avares://MineGoldLauncher/Assets/logo.png"));
            LogoImage.Source = Bitmap.DecodeToWidth(s, 168);
        }
        catch { }
    }

    private void LoadProfile()
    {
        UserNameLabel.Text = _profile.Username;
        NickBox.Text = _profile.Username;
        AvatarInitials.Text = string.IsNullOrEmpty(_profile.Username)
            ? "P" : _profile.Username[..1].ToUpper();
        RamSlider.Maximum = SystemRam.TotalMb;
        RamSlider.Value = Math.Min(_profile.RamMb, SystemRam.TotalMb);
        RamLabel.Text = $"{_profile.RamMb} МБ";
        JavaArgsBox.Text = _profile.JavaArgs;
    }

    private void SaveProfile_Click(object? sender, RoutedEventArgs e)
    {
        _profile.Username = NickBox.Text?.Trim() ?? "";
        UserNameLabel.Text = _profile.Username;
        AvatarInitials.Text = string.IsNullOrEmpty(_profile.Username)
            ? "P" : _profile.Username[..1].ToUpper();
        StatusLabel.Text = "Профиль сохранён";
    }

    private void SaveSettings_Click(object? sender, RoutedEventArgs e)
    {
        _profile.RamMb = (int)RamSlider.Value;
        _profile.JavaArgs = JavaArgsBox.Text?.Trim() ?? "";
        StatusLabel.Text = "Настройки сохранены";
    }

    private void RamSlider_ValueChanged(object? sender, RangeBaseValueChangedEventArgs e) =>
        RamLabel.Text = $"{(int)e.NewValue} МБ";

    // ─── Темы ───────────────────────────────────────────────────────────

    private void BuildThemeSwatches()
    {
        ThemeSwatchPanel.Children.Clear();
        foreach (var preset in _theme.All)
            ThemeSwatchPanel.Children.Add(MakeSwatch(preset));
    }

    private Border MakeSwatch(ThemePreset preset)
    {
        var bg = ThemeService.Parse(preset.BgBase);
        var accent = ThemeService.Parse(preset.Accent);
        var accent2 = ThemeService.Parse(preset.Accent2);
        var border = new Border
        {
            Width = 58,
            Height = 56,
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 0, 8, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            Background = new SolidColorBrush(bg),
            BorderThickness = new Thickness(preset.Id == _theme.Current.Id ? 2 : 1),
            BorderBrush = preset.Id == _theme.Current.Id
                ? new SolidColorBrush(accent)
                : new SolidColorBrush(Color.FromArgb(0x50, accent.R, accent.G, accent.B)),
        };
        var grid = new Grid { Margin = new Thickness(6) };
        grid.Children.Add(new TextBlock
        {
            Text = preset.Name,
            FontSize = 9,
            Foreground = new SolidColorBrush(ThemeService.Parse(preset.TextMuted)),
            VerticalAlignment = VerticalAlignment.Top,
        });
        var dots = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        dots.Children.Add(new Ellipse
            { Width = 9, Height = 9, Fill = new SolidColorBrush(accent) });
        dots.Children.Add(new Ellipse
            { Width = 9, Height = 9, Fill = new SolidColorBrush(accent2) });
        grid.Children.Add(dots);
        border.Child = grid;
        ToolTip.SetTip(border, preset.Name);
        border.PointerPressed += (_, _) =>
        {
            _ = ApplyThemeAnimated(preset);
            _profile.ThemeId = preset.Id;
        };
        border.PointerEntered += (_, _) => border.Opacity = 0.8;
        border.PointerExited += (_, _) => border.Opacity = 1.0;
        return border;
    }

    private async Task ApplyThemeAnimated(ThemePreset preset)
    {
        await Fade(ThemeOverlay, 0, 0.45, 130);
        _theme.Apply(preset);
        BuildThemeSwatches();
        SyncAccentBoxes();
        await Fade(ThemeOverlay, 0.45, 0, 220);
    }

    private void SyncAccentBoxes()
    {
        _suppressAccentChange = true;
        try
        {
            AccentHexBox.Text = _theme.Current.Accent;
            Accent2HexBox.Text = _theme.Current.Accent2;
            BgHexBox.Text = _theme.Current.BgBase;
        }
        finally { _suppressAccentChange = false; }
    }

    private void AccentHexBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(AccentHexBox.Text, AccentPreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            copy.Accent = hex;
            copy.AccentGlow = ThemeService.ToHex(ThemeService.Lighten(ThemeService.Parse(hex), 40));
            copy.AccentDim = ThemeService.ToHex(ThemeService.Darken(ThemeService.Parse(hex), 60));
            _theme.Apply(copy);
        });
    }

    private void Accent2HexBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(Accent2HexBox.Text, Accent2PreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            copy.Accent2 = hex;
            copy.Accent2Glow = ThemeService.ToHex(ThemeService.Lighten(ThemeService.Parse(hex), 30));
            copy.Accent2Dim = ThemeService.ToHex(ThemeService.Darken(ThemeService.Parse(hex), 60));
            _theme.Apply(copy);
        });
    }

    private void BgHexBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressAccentChange) return;
        ApplyHexChange(BgHexBox.Text, BgPreviewBorder, hex =>
        {
            var copy = ShallowCopy(_theme.Current);
            var c = ThemeService.Parse(hex);
            copy.BgBase = hex;
            copy.BgSidebar = ThemeService.ToHex(ThemeService.Offset(c, -4, -4, -4));
            copy.BgSurface = ThemeService.ToHex(ThemeService.Offset(c, 5, 5, 5));
            copy.BgCard = ThemeService.ToHex(ThemeService.Offset(c, 5, 5, 5));
            copy.BgInput = copy.BgSurface;
            copy.BorderSubtle = ThemeService.ToHex(ThemeService.Offset(c, 13, 14, 22));
            copy.BorderMedium = ThemeService.ToHex(ThemeService.Offset(c, 25, 28, 43));
            copy.NavSelected = ThemeService.ToHex(ThemeService.Offset(c, 9, 10, 18));
            _theme.Apply(copy);
        });
    }

    private static void ApplyHexChange(string? raw, Border preview, Action<string> apply)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;
        var hex = raw.Trim();
        if (hex.Length < 6) return;
        if (!hex.StartsWith('#')) hex = "#" + hex;
        if (hex.Length != 7) return;
        try
        {
            preview.Background = new SolidColorBrush(ThemeService.Parse(hex));
            apply(hex);
        }
        catch { }
    }

    private static ThemePreset ShallowCopy(ThemePreset p) => new()
    {
        Id = p.Id, Name = p.Name, BuiltIn = p.BuiltIn,
        BgBase = p.BgBase, BgSurface = p.BgSurface, BgSidebar = p.BgSidebar,
        BgInput = p.BgInput, BgCard = p.BgCard,
        Accent = p.Accent, AccentDim = p.AccentDim, AccentGlow = p.AccentGlow,
        AccentText = p.AccentText,
        Accent2 = p.Accent2, Accent2Dim = p.Accent2Dim, Accent2Glow = p.Accent2Glow,
        Accent2Text = p.Accent2Text,
        TextPrimary = p.TextPrimary, TextSecondary = p.TextSecondary,
        TextMuted = p.TextMuted, TextDim = p.TextDim,
        BorderSubtle = p.BorderSubtle, BorderMedium = p.BorderMedium,
        NavSelected = p.NavSelected,
    };

    // Встроенного ColorDialog в Avalonia нет — hex-код вводится вручную.
    private void PickAccent1_Click(object? sender, RoutedEventArgs e)
    {
        AccentHexBox.Focus();
        StatusLabel.Text = "Вставь hex-код цвета вручную (например #D49A18)";
    }

    private void PickAccent2_Click(object? sender, RoutedEventArgs e)
    {
        Accent2HexBox.Focus();
        StatusLabel.Text = "Вставь hex-код цвета вручную (например #3D7ABD)";
    }

    private void PickBg_Click(object? sender, RoutedEventArgs e)
    {
        BgHexBox.Focus();
        StatusLabel.Text = "Вставь hex-код цвета вручную (например #111318)";
    }

    private void SaveCustomPreset_Click(object? sender, RoutedEventArgs e)
    {
        var name = CustomPresetNameBox.Text?.Trim() ?? "";
        if (name == "") return;
        var preset = ShallowCopy(_theme.Current);
        preset.Id = "custom-" + Guid.NewGuid().ToString("N")[..8];
        preset.Name = name;
        preset.BuiltIn = false;
        _theme.SaveCustom(preset);
        _profile.ThemeId = preset.Id;
        CustomPresetNameBox.Text = "";
        BuildThemeSwatches();
        StatusLabel.Text = $"Пресет «{name}» сохранён";
    }
}
