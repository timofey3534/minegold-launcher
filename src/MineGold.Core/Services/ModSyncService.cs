using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MineGold.Core.Models;

namespace MineGold.Core.Services;

public record SyncProgress(int Done, int Total, string FileName);

public class ModSyncService
{
    private static readonly HttpClient Http = new();
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task SyncAsync(
        ServerProfile profile,
        IProgress<SyncProgress> progress,
        CancellationToken ct = default)
    {
        int total = 0;
        List<ModEntry> mods = [];
        List<ModEntry> shaders = [];

        if (profile.ModManifestUrl != null && profile.ModsDirectory != null)
        {
            mods = await FetchManifest(profile.ModManifestUrl, ct);
            total += mods.Count;
        }
        if (profile.ShaderManifestUrl != null && profile.ShadersDirectory != null)
        {
            shaders = await FetchManifest(profile.ShaderManifestUrl, ct);
            total += shaders.Count;
        }

        if (total == 0) return;

        int done = 0;
        if (mods.Count > 0)
            done = await SyncFiles(mods, profile.ModsDirectory!, "*.jar", done, total, progress, ct);
        if (shaders.Count > 0)
            await SyncFiles(shaders, profile.ShadersDirectory!, "*.zip", done, total, progress, ct);
    }

    private async Task<List<ModEntry>> FetchManifest(string url, CancellationToken ct)
    {
        try { return ParseManifest(await Http.GetStringAsync(url, ct)); }
        catch { return []; }
    }

    private static async Task<int> SyncFiles(
        List<ModEntry> entries, string dir, string pattern,
        int done, int total,
        IProgress<SyncProgress> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        var remote = entries.ToDictionary(e => e.Filename, StringComparer.OrdinalIgnoreCase);

        foreach (var local in Directory.GetFiles(dir, pattern))
            if (!remote.ContainsKey(Path.GetFileName(local)))
                File.Delete(local);

        foreach (var entry in entries)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(dir, entry.Filename);

            if (File.Exists(dest) && Md5OfFile(dest) == entry.Md5)
            {
                progress.Report(new(++done, total, entry.Filename));
                continue;
            }

            progress.Report(new(done, total, entry.Filename));
            var bytes = await Http.GetByteArrayAsync(entry.Url, ct);
            await File.WriteAllBytesAsync(dest, bytes, ct);
            progress.Report(new(++done, total, entry.Filename));
        }
        return done;
    }

    // Поддерживает два формата: { "files": [...] } и просто [...]
    private static List<ModEntry> ParseManifest(string json)
    {
        var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
            return doc.Deserialize<List<ModEntry>>(JsonOpts) ?? [];

        if (doc.RootElement.TryGetProperty("files", out var filesEl))
            return filesEl.Deserialize<List<ModEntry>>(JsonOpts) ?? [];

        return [];
    }

    private static string Md5OfFile(string path)
    {
        using var md5 = MD5.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(md5.ComputeHash(stream)).ToLower();
    }
}

public class ModEntry
{
    [JsonPropertyName("filename")]
    public string Filename { get; set; } = "";

    [JsonPropertyName("url")]
    public string Url { get; set; } = "";

    [JsonPropertyName("md5")]
    public string Md5 { get; set; } = "";
}
