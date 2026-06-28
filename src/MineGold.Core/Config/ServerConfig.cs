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
            Description = "В разработке",
            Host = "donator26.gamely.pro",
            Port = 25565,
            MinecraftVersion = "1.20.1",
            Type = ServerType.Modded,
            IsComingSoon = true,
            ForgeVersion = "1.20.1-forge-47.2.0",
            ModManifestUrl = "http://185.69.121.200:13377/modded/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "modded", "mods"),
        },
        new ServerProfile
        {
            Id = "vanilla",
            Name = "MineGold Vanilla",
            Description = "26.1.2 · Fabric",
            Host = "donator26.gamely.pro",
            Port = 30818,
            MinecraftVersion = "26.1.2",
            ClientVersion = "26.1.2",
            FabricVersion = "0.19.3",
            Type = ServerType.Vanilla,
            MapUrl = "http://donator26.gamely.pro:20195/",
            ModManifestUrl = "http://185.69.121.200:13377/vanilla/mods-manifest.json",
            ModsDirectory = Path.Combine(AppData, "game", "vanilla", "mods"),
            ShaderManifestUrl = "http://185.69.121.200:13377/vanilla/shaderpacks-manifest.json",
            ShadersDirectory = Path.Combine(AppData, "game", "vanilla", "shaderpacks"),
        },
    ];
}
