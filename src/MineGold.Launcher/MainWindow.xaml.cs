using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using MineGold.Core.Config;
using MineGold.Core.Models;
using MineGold.Core.Services;

namespace MineGold.Launcher;

public partial class MainWindow : Window
{
    private readonly ProfileStorage _profile = new();
    private readonly ModSyncService _modSync = new();
    private readonly ServerStatusService _status = new();
    private readonly UpdateCheckService _updateCheck = new();
    private readonly LaunchService _launch;

    private CancellationTokenSource? _launchCts;
    private string? _updateUrl;

    public MainWindow()
    {
        InitializeComponent();
        _launch = new LaunchService(_profile);

        LoadLogo();
        LoadProfile();

        _ = RefreshServerStatusesAsync();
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
        RamSlider.Value = _profile.RamMb;
        RamLabel.Text = $"{_profile.RamMb} МБ";
        JavaArgsBox.Text = _profile.JavaArgs;
    }

    private async Task RefreshServerStatusesAsync()
    {
        var modded = ServerConfig.Servers[0];
        var vanilla = ServerConfig.Servers[1];

        var t1 = _status.PingAsync(modded.Host, modded.Port);
        var t2 = _status.PingAsync(vanilla.Host, vanilla.Port);
        await Task.WhenAll(t1, t2);

        var s1 = t1.Result;
        var s2 = t2.Result;

        Dispatcher.Invoke(() =>
        {
            ModdedStatus.Text = s1.Online ? "Онлайн" : "Офлайн";
            ModdedPlayers.Text = s1.Online ? $"{s1.Players} / {s1.MaxPlayers}" : "";
            VanillaStatus.Text = s2.Online ? "Онлайн" : "Офлайн";
            VanillaPlayers.Text = s2.Online ? $"{s2.Players} / {s2.MaxPlayers}" : "";
            ModdedPlayBtn.IsEnabled = true;
            VanillaPlayBtn.IsEnabled = true;
        });
    }

    private async Task CheckForUpdatesAsync()
    {
        var update = await _updateCheck.CheckAsync();
        if (update is null) return;

        Dispatcher.Invoke(() =>
        {
            _updateUrl = update.DownloadUrl;
            UpdateBannerText.Text = $"Доступно обновление лаунчера: v{update.Version}";
            UpdateBanner.Visibility = Visibility.Visible;
        });
    }

    private void UpdateDownload_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_updateUrl))
            Process.Start(new ProcessStartInfo(_updateUrl) { UseShellExecute = true });
    }

    // --- Navigation ---

    private void ShowPage(UIElement page)
    {
        ServersPage.Visibility = Visibility.Collapsed;
        ProfilePage.Visibility = Visibility.Collapsed;
        SettingsPage.Visibility = Visibility.Collapsed;
        page.Visibility = Visibility.Visible;
    }

    private void SetActiveNav(Button active)
    {
        NavServers.Style = (Style)FindResource("NavButton");
        NavProfile.Style = (Style)FindResource("NavButton");
        NavSettings.Style = (Style)FindResource("NavButton");
        active.Style = (Style)FindResource("NavButtonActive");
    }

    private void NavServers_Click(object sender, RoutedEventArgs e) { ShowPage(ServersPage); SetActiveNav(NavServers); }
    private void NavProfile_Click(object sender, RoutedEventArgs e) { ShowPage(ProfilePage); SetActiveNav(NavProfile); }
    private void NavSettings_Click(object sender, RoutedEventArgs e) { ShowPage(SettingsPage); SetActiveNav(NavSettings); }

    // --- Play ---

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

    // --- Profile / Settings ---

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

    private void EditName_Click(object sender, MouseButtonEventArgs e)
    {
        ShowPage(ProfilePage);
        SetActiveNav(NavProfile);
        NickBox.Focus();
    }

    // --- Window chrome ---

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
