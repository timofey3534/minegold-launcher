using System.Text.Json;
using System.Text.Json.Serialization;

namespace MineGold.Core.Services;

public record UpdateInfo(string Version, string DownloadUrl, string Changelog);

public class UpdateCheckService
{
    public const string CurrentVersion = "1.0.0";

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
