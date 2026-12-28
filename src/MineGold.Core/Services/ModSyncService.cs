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
    private const int Parallelism = 4;

    private record ManifestResult(List<ModEntry> Entries, string Fingerprint, bool Changed);

    public async Task SyncAsync(
        ServerProfile profile,
        IProgress<SyncProgress> progress,
        CancellationToken ct = default)
    {
        ManifestResult? modsResult    = null;
        ManifestResult? shadersResult = null;
        ManifestResult? configsResult = null;

        if (profile.ModManifestUrl != null && profile.ModsDirectory != null)
            modsResult = await FetchManifest(profile.ModManifestUrl, profile.ModsDirectory, ct);

        if (profile.ShaderManifestUrl != null && profile.ShadersDirectory != null)
            shadersResult = await FetchManifest(profile.ShaderManifestUrl, profile.ShadersDirectory, ct);

        if (profile.ConfigManifestUrl != null && profile.ConfigsDirectory != null)
            configsResult = await FetchManifest(profile.ConfigManifestUrl, profile.ConfigsDirectory, ct);

        // If nothing changed on the server, exit immediately — no downloads
        if ((modsResult is null || !modsResult.Changed) &&
            (shadersResult is null || !shadersResult.Changed) &&
            (configsResult is null || !configsResult.Changed))
            return;

        int total = 0;
        if (modsResult?.Changed == true)    total += modsResult.Entries.Count;
        if (shadersResult?.Changed == true) total += shadersResult.Entries.Count;
        if (configsResult?.Changed == true) total += configsResult.Entries.Count;

        int done = 0;

        if (modsResult?.Changed == true && profile.ModsDirectory != null)
        {
            done = await SyncFiles(modsResult.Entries, profile.ModsDirectory, "*.jar",
                done, total, progress, ct);
            WriteEtag(profile.ModsDirectory, modsResult.Fingerprint);
        }

        if (shadersResult?.Changed == true && profile.ShadersDirectory != null)
        {
            await SyncFiles(shadersResult.Entries, profile.ShadersDirectory, "*.zip",
                done, total, progress, ct);
            WriteEtag(profile.ShadersDirectory, shadersResult.Fingerprint);
        }

        if (configsResult?.Changed == true && profile.ConfigsDirectory != null)
        {
            // Configs are merged, never deleted: only files listed in the manifest
            // are overwritten, the rest of the user's config folder stays untouched.
            await SyncFiles(configsResult.Entries, profile.ConfigsDirectory, "*",
                done, total, progress, ct, deleteObsolete: false);
            WriteEtag(profile.ConfigsDirectory, configsResult.Fingerprint);
        }
    }

    // Fetches the manifest and checks whether it changed since last sync.
    // If unchanged (etag matches), returns Changed=false with empty Entries.
    private static async Task<ManifestResult> FetchManifest(
        string url, string dir, CancellationToken ct)
    {
        string json;
        try { json = await Http.GetStringAsync(url, ct); }
        catch { return new([], "", false); }

        // Fingerprint = updated_at if present, else MD5 of raw JSON
        var fingerprint = ExtractUpdatedAt(json) ?? Md5OfString(json);

        var etagFile = Path.Combine(dir, ".manifest-etag");
        if (File.Exists(etagFile) && File.ReadAllText(etagFile).Trim() == fingerprint)
            return new([], fingerprint, false);   // server unchanged

        return new(ParseManifest(json), fingerprint, true);
    }

    private static void WriteEtag(string dir, string fingerprint)
    {
        try { File.WriteAllText(Path.Combine(dir, ".manifest-etag"), fingerprint); }
        catch { }
    }

    private static async Task<int> SyncFiles(
        List<ModEntry> entries, string dir, string pattern,
        int startDone, int total,
        IProgress<SyncProgress> progress, CancellationToken ct,
        bool deleteObsolete = true)
    {
        Directory.CreateDirectory(dir);
        var remote = entries.ToDictionary(e => e.Filename, StringComparer.OrdinalIgnoreCase);

        // Delete obsolete local files (mods/shaders only; configs are merged)
        if (deleteObsolete)
        {
            foreach (var local in Directory.GetFiles(dir, pattern))
                if (!remote.ContainsKey(Path.GetFileName(local)))
                    File.Delete(local);
        }

        // Which files actually need downloading (missing or MD5 mismatch)
        var toDownload = entries.Where(e =>
        {
            var dest = ResolveDestination(dir, e.Filename);
            return !File.Exists(dest) || Md5OfFile(dest) != e.Md5;
        }).ToHashSet();

        int done = startDone + (entries.Count - toDownload.Count);

        foreach (var ok in entries.Where(e => !toDownload.Contains(e)))
            progress.Report(new(done, total, ok.Filename));

        var sem = new SemaphoreSlim(Parallelism);
        int downloaded = done;

        var tasks = toDownload.Select(async entry =>
        {
            await sem.WaitAsync(ct);
            try
            {
                ct.ThrowIfCancellationRequested();
                progress.Report(new(downloaded, total, entry.Filename));

                var dest  = ResolveDestination(dir, entry.Filename);
                var bytes = await Http.GetByteArrayAsync(entry.Url, ct);
                var parent = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);
                await File.WriteAllBytesAsync(dest, bytes, ct);

                int d = Interlocked.Increment(ref downloaded);
                progress.Report(new(d, total, entry.Filename));
            }
            finally { sem.Release(); }
        });

        await Task.WhenAll(tasks);
        return downloaded;
    }

    private static string ResolveDestination(string dir, string filename)
    {
        var root = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(dir, filename));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Недопустимый путь в манифесте: {filename}");
        return full;
    }

    private static string? ExtractUpdatedAt(string json)
    {
        try
        {
            var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("updated_at", out var ua))
                return ua.GetString();
        }
        catch { }
        return null;
    }

    private static string Md5OfString(string s) =>
        Convert.ToHexString(MD5.HashData(System.Text.Encoding.UTF8.GetBytes(s))).ToLower();

    private static string Md5OfFile(string path)
    {
        using var md5    = MD5.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(md5.ComputeHash(stream)).ToLower();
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
}

public class ModEntry
{
    [JsonPropertyName("filename")] public string Filename { get; set; } = "";
    [JsonPropertyName("url")]      public string Url      { get; set; } = "";
    [JsonPropertyName("md5")]      public string Md5      { get; set; } = "";
}
