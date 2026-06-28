namespace MineGold.Core.Models;

public class NewsItem
{
    public required string Title { get; init; }
    public required string Date { get; init; }
    public string? Icon { get; init; }
}
