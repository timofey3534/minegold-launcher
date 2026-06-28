namespace MineGold.Core.Models;

public class ModEntry
{
    public required string FileName { get; init; }
    public required string Md5 { get; init; }
    public required string DownloadUrl { get; init; }
    public long Size { get; init; }
}
