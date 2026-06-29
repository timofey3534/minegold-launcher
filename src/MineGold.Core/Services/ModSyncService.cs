using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using MineGold.Core.Models;

namespace MineGold.Core.Services;

public record SyncProgress(int Done, int Total, string FileName);

public class ModSyncService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    // Cache: server ID → last successful sync time. Skips re-sync within 30 minutes.
    private static readonly Dictionary<string, DateTime> _syncCache = new();
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);

    // Max concurrent downloads
    private const int Parallelism = 4;

    public async Task SyncAsync(
        ServerProfile profile,
        IProgress<SyncProgress> progress,
        CancellationToken ct = default)
    {
        // Skip if recently synced for this profile
        if (_syncCache.TryGetValue(profile.Id, out var lastSync) &&
            DateTime.UtcNow - lastSync < CacheTtl)
            return;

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

        if (total == 0)
        {
            _syncCache[profile.Id] = DateTime.UtcNow;
            return;
        }

        int done = 0;
        if (mods.Count > 0)
            done = await SyncFiles(mods, profile.ModsDirectory!, "*.jar", done, total, progress, ct);
        if (shaders.Count > 0)
            await SyncFiles(shaders, profile.ShadersDirectory!, "*.zip", done, total, progress, ct);

        _syncCache[profile.Id] = DateTime.UtcNow;
    }

    private async Task<List<ModEntry>> FetchManifest(string url, CancellationToken ct)
    {
        try { return ParseManifest(await Http.GetStringAsync(url, ct)); }
        catch { return []; }
    }

    private static async Task<int> SyncFiles(
        List<ModEntry> entries, string dir, string pattern,
        int startDone, int total,
        IProgress<SyncProgress> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        var remote = entries.ToDictionary(e => e.Filename, StringComparer.OrdinalIgnoreCase);

        // Remove obsolete local files
        foreach (var local in Directory.GetFiles(dir, pattern))
            if (!remote.ContainsKey(Path.GetFileName(local)))
                File.Delete(local);

        // Determine which files actually need downloading
        var toDownload = entries.Where(e =>
        {
            var dest = Path.Combine(dir, e.Filename);
            return !File.Exists(dest) || Md5OfFile(dest) != e.Md5;
        }).ToList();

        // Already-good files count as done immediately
        int alreadyOk = entries.Count - toDownload.Count;
        int done = startDone + alreadyOk;

        foreach (var entry in entries.Where(e => !toDownload.Contains(e)))
            progress.Report(new(done, total, entry.Filename));

        // Parallel download with bounded concurrency
        var semaphore = new SemaphoreSlim(Parallelism);
        int downloaded = done;

        var tasks = toDownload.Select(async entry =>
        {
            await semaphore.WaitAsync(ct);
            try
            {
                ct.ThrowIfCancellationRequested();
                progress.Report(new(downloaded, total, entry.Filename));

                var dest = Path.Combine(dir, entry.Filename);
                var bytes = await Http.GetByteArrayAsync(entry.Url, ct);
                await File.WriteAllBytesAsync(dest, bytes, ct);

                int d = Interlocked.Increment(ref downloaded);
                progress.Report(new(d, total, entry.Filename));
            }
            finally { semaphore.Release(); }
        });

        await Task.WhenAll(tasks);
        return downloaded;
    }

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
