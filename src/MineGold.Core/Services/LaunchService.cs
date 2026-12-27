using System.Diagnostics;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ModLoaders.FabricMC;
using CmlLib.Core.ProcessBuilder;
using MineGold.Core.Models;

namespace MineGold.Core.Services;

public class LaunchService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private readonly ProfileStorage _profile;

    public LaunchService(ProfileStorage profile) => _profile = profile;

    public async Task LaunchAsync(
        ServerProfile server,
        IProgress<string>? statusProgress = null,
        CancellationToken ct = default)
    {
        var gamePath = new MinecraftPath(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "MineGold", "game", server.Id));

        var launcher = new MinecraftLauncher(gamePath);
        launcher.FileProgressChanged += (_, e) =>
            statusProgress?.Report($"Скачиваю: {e.Name} ({e.ProgressedTasks}/{e.TotalTasks})");

        string version;

        if (server.FabricVersion != null)
        {
            statusProgress?.Report("Установка Fabric...");
            var fabric = new FabricInstaller(new HttpClient());
            var mcVersion = server.ClientVersion ?? server.MinecraftVersion;
            version = await fabric.Install(mcVersion, server.FabricVersion, gamePath);
            await launcher.InstallAsync(version, ct);
        }
        else if (server.NeoForgeVersion != null)
        {
            // CmlLib does not ship a NeoForge installer, so install vanilla first,
            // run the official NeoForge installer, then launch the generated version.
            statusProgress?.Report($"Установка Minecraft {server.MinecraftVersion}...");
            await launcher.InstallAsync(server.MinecraftVersion, ct);

            var neoforgeId = $"neoforge-{server.NeoForgeVersion}";
            var neoforgeVersionDir = Path.Combine(gamePath.BasePath, "versions", neoforgeId);
            if (!IsNeoForgeInstalled(gamePath.BasePath, neoforgeVersionDir, server.NeoForgeVersion))
            {
                statusProgress?.Report("Установка NeoForge (первый запуск, ~2 мин)...");
                await InstallNeoForgeAsync(gamePath.BasePath, server.MinecraftVersion,
                    server.NeoForgeVersion, statusProgress, ct);
            }

            version = neoforgeId;
        }
        else if (server.ForgeVersion != null)
        {
            // In CmlLib 4.0, Forge is not in Mojang's version manifest.
            // We install vanilla first, then run the Forge installer jar
            // which creates the version folder, then BuildProcessAsync directly.
            statusProgress?.Report($"Установка Minecraft {server.MinecraftVersion}...");
            await launcher.InstallAsync(server.MinecraftVersion, ct);

            var forgeVersionDir = Path.Combine(gamePath.BasePath, "versions", server.ForgeVersion);
            if (!IsForgeInstalled(gamePath.BasePath, forgeVersionDir,
                    server.MinecraftVersion, ExtractForgeNumber(server.ForgeVersion)))
            {
                statusProgress?.Report("Установка Forge (первый запуск, ~2 мин)...");
                await InstallForgeAsync(gamePath.BasePath, server.MinecraftVersion,
                    ExtractForgeNumber(server.ForgeVersion), statusProgress, ct);
            }

            version = server.ForgeVersion;
            // Don't call InstallAsync for forge — the forge installer handled libraries
        }
        else
        {
            version = server.ClientVersion ?? server.MinecraftVersion;
            await launcher.InstallAsync(version, ct);
        }

        var process = await launcher.BuildProcessAsync(version, new MLaunchOption
        {
            Session = MSession.CreateOfflineSession(_profile.Username),
            MaximumRamMb = EffectiveRamMb(statusProgress),
            ExtraJvmArguments = ParseJvmArgs(_profile.JavaArgs),
            ServerIp = server.Host,
            ServerPort = server.Port,
        });

        ServersDatService.EnsureServer(gamePath.BasePath, server);

        process.StartInfo.UseShellExecute = false;
        process.Start();
        statusProgress?.Report("Minecraft запущен");
    }

    // ─── Forge helpers ───────────────────────────────────────────────────────────

    private static bool IsForgeInstalled(string gameDir, string forgeVersionDir,
        string mcVersion, string forgeNumber)
    {
        if (!Directory.Exists(forgeVersionDir)) return false;
        // Forge is installed if there's a .json version file
        if (Directory.GetFiles(forgeVersionDir, "*.json").Length == 0) return false;

        // The .json alone is not enough: with a partial/stale install the Forge
        // client jars may be missing from libraries/, and Forge then dies during
        // mod scanning with "Invalid paths argument, contained no existing paths".
        var forgeClient = Path.Combine(gameDir, "libraries", "net", "minecraftforge",
            "forge", $"{mcVersion}-{forgeNumber}", $"forge-{mcVersion}-{forgeNumber}-client.jar");
        if (!File.Exists(forgeClient)) return false;

        var mcClientDir = Path.Combine(gameDir, "libraries", "net", "minecraft", "client");
        if (!Directory.Exists(mcClientDir)) return false;
        var srgExists   = Directory.GetFiles(mcClientDir, "client-*-srg.jar",   SearchOption.AllDirectories).Length > 0;
        var extraExists = Directory.GetFiles(mcClientDir, "client-*-extra.jar", SearchOption.AllDirectories).Length > 0;
        return srgExists && extraExists;
    }

    // "1.20.1-forge-47.2.0" → "47.2.0"
    private static string ExtractForgeNumber(string forgeVersion)
    {
        var parts = forgeVersion.Split('-');
        return parts.Length >= 3 ? parts[^1] : forgeVersion;
    }

    private static async Task InstallForgeAsync(
        string gameDir, string mcVersion, string forgeNumber,
        IProgress<string>? progress, CancellationToken ct)
    {
        var installerUrl = $"https://maven.minecraftforge.net/net/minecraftforge/forge/" +
                           $"{mcVersion}-{forgeNumber}/forge-{mcVersion}-{forgeNumber}-installer.jar";

        var installerJar = Path.Combine(Path.GetTempPath(), $"forge-{mcVersion}-{forgeNumber}-installer.jar");

        if (!File.Exists(installerJar))
        {
            progress?.Report("Скачиваю Forge installer...");
            var bytes = await Http.GetByteArrayAsync(installerUrl, ct);
            await File.WriteAllBytesAsync(installerJar, bytes, ct);
        }

        // Forge installer requires launcher_profiles.json to exist (it checks for it)
        var profilesFile = Path.Combine(gameDir, "launcher_profiles.json");
        if (!File.Exists(profilesFile))
            await File.WriteAllTextAsync(profilesFile,
                """{"profiles":{},"selectedProfile":"(Default)","authenticationDatabase":{}}""", ct);

        // Forge needs the vanilla client jar to merge with
        var vanillaJar = Path.Combine(gameDir, "versions", mcVersion, $"{mcVersion}.jar");
        if (!File.Exists(vanillaJar))
            throw new Exception($"Vanilla jar не найден: {vanillaJar}\nПереустановите Minecraft {mcVersion} через настройки.");

        var java = FindJava(gameDir, 17);
        var logFile = Path.Combine(Path.GetTempPath(), $"forge-install-{mcVersion}-{forgeNumber}.log");
        progress?.Report($"Запускаю Forge installer (Java: {Path.GetDirectoryName(java)})...");

        var psi = new ProcessStartInfo(java)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = gameDir,
        };
        psi.ArgumentList.Add("-jar");
        psi.ArgumentList.Add(installerJar);
        psi.ArgumentList.Add("--installClient");
        psi.ArgumentList.Add(gameDir);

        using var proc = Process.Start(psi)
            ?? throw new Exception("Не удалось запустить Forge installer");

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = proc.StandardError.ReadToEndAsync(ct);

        await proc.WaitForExitAsync(ct);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        var fullLog = $"=== STDOUT ===\n{stdout}\n=== STDERR ===\n{stderr}";
        await File.WriteAllTextAsync(logFile, fullLog, ct);

        if (proc.ExitCode != 0)
        {
            var combined = stdout + "\n" + stderr;
            var meaningful = combined.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                     .Where(l => !l.TrimStart().StartsWith("at ") && l.Trim().Length > 0)
                                     .TakeLast(5)
                                     .Select(l => l.Trim());
            throw new Exception(
                $"Forge installer завершился с кодом {proc.ExitCode}.\n\n" +
                $"{string.Join("\n", meaningful)}\n\nПолный лог: {logFile}");
        }
    }

    // ─── NeoForge helpers ────────────────────────────────────────────────────────

    private static bool IsNeoForgeInstalled(string gameDir, string versionDir, string neoforgeVersion)
    {
        var versionJson = Path.Combine(versionDir, $"neoforge-{neoforgeVersion}.json");
        if (!File.Exists(versionJson)) return false;

        var libDir = Path.Combine(gameDir, "libraries", "net", "neoforged", "neoforge", neoforgeVersion);
        return File.Exists(Path.Combine(libDir, $"neoforge-{neoforgeVersion}-client.jar"))
            && File.Exists(Path.Combine(libDir, $"neoforge-{neoforgeVersion}-universal.jar"));
    }

    private static async Task InstallNeoForgeAsync(
        string gameDir, string mcVersion, string neoforgeVersion,
        IProgress<string>? progress, CancellationToken ct)
    {
        var installerUrl = $"https://maven.neoforged.net/releases/net/neoforged/neoforge/" +
                           $"{neoforgeVersion}/neoforge-{neoforgeVersion}-installer.jar";
        var installerJar = Path.Combine(Path.GetTempPath(), $"neoforge-{neoforgeVersion}-installer.jar");

        if (!File.Exists(installerJar) || new FileInfo(installerJar).Length < 100_000)
        {
            progress?.Report("Скачиваю NeoForge installer...");
            var bytes = await Http.GetByteArrayAsync(installerUrl, ct);
            await File.WriteAllBytesAsync(installerJar, bytes, ct);
        }

        // Installers require launcher_profiles.json to exist
        var profilesFile = Path.Combine(gameDir, "launcher_profiles.json");
        if (!File.Exists(profilesFile))
            await File.WriteAllTextAsync(profilesFile,
                """{"profiles":{},"selectedProfile":"(Default)","authenticationDatabase":{}}""", ct);

        var vanillaJar = Path.Combine(gameDir, "versions", mcVersion, $"{mcVersion}.jar");
        if (!File.Exists(vanillaJar))
            throw new Exception($"Vanilla jar не найден: {vanillaJar}\nПереустановите Minecraft {mcVersion} через настройки.");

        var java = FindJava(gameDir, 21);
        var logFile = Path.Combine(Path.GetTempPath(), $"neoforge-install-{neoforgeVersion}.log");
        progress?.Report($"Запускаю NeoForge installer (Java: {Path.GetDirectoryName(java)})...");

        var psi = new ProcessStartInfo(java)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = gameDir,
        };
        psi.ArgumentList.Add("-jar");
        psi.ArgumentList.Add(installerJar);
        psi.ArgumentList.Add("--installClient");
        psi.ArgumentList.Add(gameDir);

        using var proc = Process.Start(psi)
            ?? throw new Exception("Не удалось запустить NeoForge installer");

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = proc.StandardError.ReadToEndAsync(ct);

        await proc.WaitForExitAsync(ct);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        await File.WriteAllTextAsync(logFile, $"=== STDOUT ===\n{stdout}\n=== STDERR ===\n{stderr}", ct);

        if (proc.ExitCode != 0)
        {
            var combined = stdout + "\n" + stderr;
            var meaningful = combined.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                     .Where(l => !l.TrimStart().StartsWith("at ") && l.Trim().Length > 0)
                                     .TakeLast(5)
                                     .Select(l => l.Trim());
            throw new Exception(
                $"NeoForge installer завершился с кодом {proc.ExitCode}.\n\n" +
                $"{string.Join("\n", meaningful)}\n\nПолный лог: {logFile}");
        }
    }

    // Find Java for installers/launch. Prefers CmlLib's downloaded Mojang runtimes:
    // delta = Java 21 (Minecraft 1.20.5+), gamma = Java 17 (Minecraft 1.18+).
    private static string FindJava(string gameDir, int majorVersion)
    {
        var runtimeBase = Path.Combine(gameDir, "runtime");
        if (Directory.Exists(runtimeBase))
        {
            var preferred = majorVersion >= 21
                ? new[] { "java-runtime-delta", "java-runtime-gamma", "java-runtime-beta" }
                : new[] { "java-runtime-gamma", "java-runtime-delta", "java-runtime-beta" };
            foreach (var name in preferred)
            {
                var dir = Directory.GetDirectories(runtimeBase, name, SearchOption.AllDirectories)
                                   .FirstOrDefault();
                if (dir == null) continue;
                var exe = Directory.GetFiles(dir, "java.exe", SearchOption.AllDirectories).FirstOrDefault()
                       ?? Directory.GetFiles(dir, "java",     SearchOption.AllDirectories).FirstOrDefault();
                if (exe != null) return exe;
            }
            // Fallback: any java.exe under runtime/
            var any = Directory.GetFiles(runtimeBase, "java.exe", SearchOption.AllDirectories).FirstOrDefault()
                   ?? Directory.GetFiles(runtimeBase, "java",     SearchOption.AllDirectories).FirstOrDefault();
            if (any != null) return any;
        }

        // JAVA_HOME
        var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(javaHome))
        {
            var exe = Path.Combine(javaHome, "bin", OperatingSystem.IsWindows() ? "java.exe" : "java");
            if (File.Exists(exe)) return exe;
        }

        return "java"; // PATH fallback
    }

    // ─── Helpers ─────────────────────────────────────────────────────────────────

    // Never give the JVM more than (total RAM − 4 GB): oversized Xmx starves
    // native memory/metaspace and ends in "insufficient memory" JVM crashes.
    private int EffectiveRamMb(IProgress<string>? progress)
    {
        var cap = Math.Max(2048, SystemRam.TotalMb - 4096);
        var effective = Math.Clamp(_profile.RamMb, 2048, cap);
        if (effective != _profile.RamMb)
            progress?.Report($"RAM скорректирована: {_profile.RamMb} → {effective} МБ (лимит системы)");
        return effective;
    }

    private static List<MArgument> ParseJvmArgs(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return [];
        return raw.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                  .Select(a => new MArgument(a))
                  .ToList();
    }
}
