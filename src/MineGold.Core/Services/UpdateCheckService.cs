using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MineGold.Core.Services;

public record UpdateInfo(string Version, string DownloadUrl, string Changelog);

public class UpdateCheckService
{
    public const string CurrentVersion = "1.0.3";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            var json = await Http.GetStringAsync("http://185.69.121.200:13377/launcher/version.json", ct);
            var info = JsonSerializer.Deserialize<VersionManifest>(json, JsonOpts);
            if (info is null) return null;

            if (IsNewer(info.Version, CurrentVersion))
                return new UpdateInfo(info.Version, info.DownloadUrl ?? "", info.Changelog ?? "");

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Скачивает новый exe во временную папку, запускает bat-скрипт который
    /// ждёт завершения текущего процесса, заменяет exe и перезапускает лаунчер.
    /// После вызова приложение должно закрыться.
    /// </summary>
    public async Task ApplyUpdateAsync(string downloadUrl, IProgress<int>? progress = null)
    {
        var currentExe = Process.GetCurrentProcess().MainModule!.FileName;
        var tempExe    = Path.Combine(Path.GetTempPath(), "MineGoldLauncher_update.exe");
        var batPath    = Path.Combine(Path.GetTempPath(), "mg_update.bat");

        // Скачиваем с прогрессом
        using var http = new HttpClient();
        using var response = await http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1L;
        await using var src  = await response.Content.ReadAsStreamAsync();
        await using var dest = File.Create(tempExe);

        var buffer = new byte[81920];
        long downloaded = 0;
        int read;
        while ((read = await src.ReadAsync(buffer)) > 0)
        {
            await dest.WriteAsync(buffer.AsMemory(0, read));
            downloaded += read;
            if (total > 0)
                progress?.Report((int)(downloaded * 100 / total));
        }

        dest.Close();

        // Bat-скрипт: ждёт 2 сек (чтобы текущий процесс успел закрыться),
        // заменяет exe, перезапускает лаунчер, самоудаляется
        var bat = $"""
            @echo off
            timeout /t 2 /nobreak >nul
            move /y "{tempExe}" "{currentExe}"
            start "" "{currentExe}"
            del "%~f0"
            """;

        await File.WriteAllTextAsync(batPath, bat);

        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{batPath}\"")
        {
            UseShellExecute  = true,
            WindowStyle      = ProcessWindowStyle.Hidden,
            CreateNoWindow   = true,
        });
    }

    private static bool IsNewer(string remote, string current)
    {
        if (!Version.TryParse(remote, out var r)) return false;
        if (!Version.TryParse(current, out var c)) return false;
        return r > c;
    }

    private class VersionManifest
    {
        [JsonPropertyName("version")] public string Version { get; set; } = "";
        [JsonPropertyName("downloadUrl")] public string? DownloadUrl { get; set; }
        [JsonPropertyName("changelog")] public string? Changelog { get; set; }
    }
}
