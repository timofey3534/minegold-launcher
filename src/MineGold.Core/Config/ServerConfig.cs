using MineGold.Core.Models;

namespace MineGold.Core.Config;

public static class ServerConfig
{
    private static readonly string AppData =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MineGold");

    public static readonly IReadOnlyList<ServerProfile> Servers =
    [
        new ServerProfile
        {
            Id = "neoforge",
            Name = "MineGold Modded",
            Description = "NeoForge 1.21.1 · 198 модов",
            Host = "minegold.myserver.best",
            Port = 25565,
            MinecraftVersion = "1.21.1",
            Type = ServerType.Modded,
            NeoForgeVersion = "21.1.268",
            ModManifestUrl = "https://amd.dedyn.io:13377/neoforge/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "neoforge", "mods"),
            ShaderManifestUrl = "https://amd.dedyn.io:13377/neoforge/shaderpacks-manifest.json",
            ShadersDirectory = Path.Combine(AppData, "game", "neoforge", "shaderpacks"),
            ConfigManifestUrl = "https://amd.dedyn.io:13377/neoforge/configs-manifest.json",
            ConfigsDirectory = Path.Combine(AppData, "game", "neoforge", "config"),
        },
        new ServerProfile
        {
            Id = "vanilla",
            Name = "MineGold Vanilla",
            Description = "26.2 · Fabric",
            Host = "199.83.103.135",
            Port = 25566,
            MinecraftVersion = "26.2",
            ClientVersion = "26.2",
            FabricVersion = "0.19.5",
            Type = ServerType.Vanilla,
            MapUrl = "http://199.83.103.135:25712/",
            ModManifestUrl = "https://amd.dedyn.io:13377/vanilla/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "vanilla", "mods"),
            ShaderManifestUrl = "https://amd.dedyn.io:13377/vanilla/shaderpacks-manifest.json",
            ShadersDirectory = Path.Combine(AppData, "game", "vanilla", "shaderpacks"),
        },
    ];
}
