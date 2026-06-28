using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ModLoaders.FabricMC;
using CmlLib.Core.ProcessBuilder;
using MineGold.Core.Models;

namespace MineGold.Core.Services;

public class LaunchService
{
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

        statusProgress?.Report("Подготовка...");

        string version;

        if (server.FabricVersion != null)
        {
            statusProgress?.Report("Установка Fabric...");
            var fabric = new FabricInstaller(new HttpClient());
            var mcVersion = server.ClientVersion ?? server.MinecraftVersion;
            version = await fabric.Install(mcVersion, server.FabricVersion, gamePath);
            await launcher.InstallAsync(version, ct);
        }
        else if (server.ForgeVersion != null)
        {
            version = server.ForgeVersion;
            await launcher.InstallAsync(version, ct);
        }
        else
        {
            version = server.ClientVersion ?? server.MinecraftVersion;
            await launcher.InstallAsync(version, ct);
        }

        var process = await launcher.BuildProcessAsync(version, new MLaunchOption
        {
            Session = MSession.CreateOfflineSession(_profile.Username),
            MaximumRamMb = _profile.RamMb,
            ExtraJvmArguments = ParseJvmArgs(_profile.JavaArgs),
            ServerIp = server.Host,
            ServerPort = server.Port,
        });

        ServersDatService.EnsureServer(gamePath.BasePath, server);

        process.StartInfo.UseShellExecute = false;
        process.Start();
        statusProgress?.Report("Minecraft запущен");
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
