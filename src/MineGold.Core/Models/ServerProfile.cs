namespace MineGold.Core.Models;

public class ServerProfile
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Host { get; init; }
    public int Port { get; init; } = 25565;
    public required string MinecraftVersion { get; init; }
    public string? ClientVersion { get; init; }
    public ServerType Type { get; init; }
    public bool IsComingSoon { get; init; }
    public string? MapUrl { get; init; }
    public string? ModManifestUrl { get; init; }
    public string? ModsDirectory { get; init; }
    public string? ShaderManifestUrl { get; init; }
    public string? ShadersDirectory { get; init; }
    public string? ConfigManifestUrl { get; init; }
    public string? ConfigsDirectory { get; init; }
    public string? ForgeVersion { get; init; }
    public string? NeoForgeVersion { get; init; }
    public string? FabricVersion { get; init; }
}

public enum ServerType { Vanilla, Modded }
