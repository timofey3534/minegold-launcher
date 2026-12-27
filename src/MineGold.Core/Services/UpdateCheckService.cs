using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MineGold.Core.Services;

public record UpdateInfo(string Version, string DownloadUrl, string Changelog, string? LinuxDownloadUrl = null);

public class UpdateCheckService
{
    public const string CurrentVersion = "1.1.2";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            var json = await Http.GetStringAsync("https://amd.dedyn.io:13377/launcher/version.json", ct);
            var info = JsonSerializer.Deserialize<VersionManifest>(json, JsonOpts);
            if (info is null) return null;

            if (IsNewer(info.Version, CurrentVersion))
                return new UpdateInfo(info.Version, info.DownloadUrl ?? "", info.Changelog ?? "",
                    info.LinuxDownloadUrl);

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Скачивает zip с новой версией, распаковывает поверх папки установки
    /// и перезапускает. После вызова приложение должно закрыться.
    /// Windows: через bat-скрипт (ждёт закрытия текущего процесса).
    /// Linux/macOS: через sh-скрипт. Формат zip одинаковый для всех ОС.
    /// </summary>
    public async Task ApplyUpdateAsync(string downloadUrl, IProgress<int>? progress = null)
    {
        var currentExe  = Process.GetCurrentProcess().MainModule!.FileName;
        var installDir  = Path.GetDirectoryName(currentExe)!;
        var tempZip     = Path.Combine(Path.GetTempPath(), "MineGoldLauncher_update.zip");
        var tempExtract = Path.Combine(Path.GetTempPath(), "MineGoldLauncher_update");

        await DownloadToFileAsync(downloadUrl, tempZip, progress);

        if (OperatingSystem.IsWindows())
            ApplyWindowsUpdate(currentExe, installDir, tempZip, tempExtract);
        else
            await ApplyUnixUpdateAsync(currentExe, installDir, tempZip, tempExtract);
    }

    private static async Task DownloadToFileAsync(string downloadUrl, string tempZip,
        IProgress<int>? progress)
    {
        // Download
        using var http = new HttpClient();
        using var response = await http.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1L;
        await using var src  = await response.Content.ReadAsStreamAsync();
        await using var dest = File.Create(tempZip);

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
    }

    private static void ApplyWindowsUpdate(string currentExe, string installDir,
        string tempZip, string tempExtract)
    {
        // PowerShell script (UTF-8 with BOM) instead of a .bat: cmd.exe mangles
        // non-ASCII paths (e.g. Cyrillic Windows usernames) in batch files, while
        // PowerShell receives Unicode paths safely via -File.
        var scriptPath = Path.Combine(Path.GetTempPath(), "mg_update.ps1");
        var pid = Environment.ProcessId;

        static string Q(string s) => s.Replace("'", "''");
        var errorLog = Path.Combine(Path.GetTempPath(), "mg_update_error.log");
        var script = $$"""
            $ErrorActionPreference = 'Stop'
            try {
                try { Wait-Process -Id {{pid}} -Timeout 20 -ErrorAction SilentlyContinue } catch { }
                Start-Sleep -Milliseconds 500
                if (Test-Path -LiteralPath '{{Q(tempExtract)}}') { Remove-Item -LiteralPath '{{Q(tempExtract)}}' -Recurse -Force }
                Add-Type -AssemblyName System.IO.Compression.FileSystem
                [System.IO.Compression.ZipFile]::ExtractToDirectory('{{Q(tempZip)}}', '{{Q(tempExtract)}}')
                Get-ChildItem -LiteralPath '{{Q(tempExtract)}}' -Force | ForEach-Object {
                    Copy-Item -LiteralPath $_.FullName -Destination '{{Q(installDir)}}' -Recurse -Force
                }
                Remove-Item -LiteralPath '{{Q(tempExtract)}}' -Recurse -Force
                Remove-Item -LiteralPath '{{Q(tempZip)}}' -Force
                Start-Process -FilePath '{{Q(currentExe)}}'
            } catch {
                $_ | Out-String | Set-Content -LiteralPath '{{Q(errorLog)}}' -Encoding UTF8
            }
            Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
            """;

        File.WriteAllText(scriptPath, script, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        Process.Start(new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow  = true,
            WindowStyle     = ProcessWindowStyle.Hidden,
        });
    }

    private static async Task ApplyUnixUpdateAsync(string currentExe, string installDir,
        string tempZip, string tempExtract)
    {
        // На Linux занятые файлы перезаписывать можно, поэтому распаковываем
        // сразу через ZipFile (внешний unzip может быть не установлен),
        // а скрипт только ждёт выхода, чинит +x, перезапускает и чистит.
        if (Directory.Exists(tempExtract)) Directory.Delete(tempExtract, true);
        ZipFile.ExtractToDirectory(tempZip, tempExtract);
        foreach (var file in Directory.GetFiles(tempExtract, "*", SearchOption.AllDirectories))
        {
            var rel  = Path.GetRelativePath(tempExtract, file);
            var dest = Path.Combine(installDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, overwrite: true);
        }

        // sh: wait for exit → chmod +x → restart → cleanup → self-delete
        var scriptPath = Path.Combine(Path.GetTempPath(), "mg_update.sh");
        var script = $"""
            #!/bin/sh
            sleep 2
            rm -rf "{tempExtract}"
            rm -f "{tempZip}"
            chmod +x "{currentExe}"
            "{currentExe}" &
            rm -- "$0"
            """;

        await File.WriteAllTextAsync(scriptPath, script);
        Process.Start(new ProcessStartInfo("sh", $"\"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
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
        [JsonPropertyName("downloadUrlLinux")] public string? LinuxDownloadUrl { get; set; }
        [JsonPropertyName("changelog")] public string? Changelog { get; set; }
    }
}
