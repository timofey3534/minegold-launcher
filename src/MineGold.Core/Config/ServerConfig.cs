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
            Id = "modded",
            Name = "MineGold Modded",
            Description = "Forge 1.20.1",
            Host = "5.9.97.124",
            Port = 30818,
            MinecraftVersion = "1.20.1",
            Type = ServerType.Modded,
            ForgeVersion = "1.20.1-forge-47.4.0",
            ModManifestUrl = "https://amd.dedyn.io:13377/modded/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "modded", "mods"),
        },
        new ServerProfile
        {
            Id = "vanilla",
            Name = "MineGold Vanilla",
            Description = "26.1.2 · Fabric",
            Host = "199.83.103.135",
            Port = 25566,
            MinecraftVersion = "26.1.2",
            ClientVersion = "26.1.2",
            FabricVersion = "0.19.3",
            Type = ServerType.Vanilla,
            MapUrl = "http://199.83.103.135:25712/",
            ModManifestUrl = "https://amd.dedyn.io:13377/vanilla/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "vanilla", "mods"),
            ShaderManifestUrl = "https://amd.dedyn.io:13377/vanilla/shaderpacks-manifest.json",
            ShadersDirectory = Path.Combine(AppData, "game", "vanilla", "shaderpacks"),
        },
    ];
}
