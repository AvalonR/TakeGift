namespace TakeGift.Models;

public class GiftItem
{
    public int Id { get; set; }
    public int GiftListId { get; set; }
    public GiftList? GiftList { get; set; }

    public string Title { get; set; } = string.Empty;
    public GiftItemKind Kind { get; set; } = GiftItemKind.Concrete;
    public int PriceCents { get; set; }
    public int Quantity { get; set; } = 1;

    /// <summary>0 = low, 1 = normal, 2 = most wanted.</summary>
    public int Priority { get; set; } = 1;

    public string? Url { get; set; }
    public string? Note { get; set; }
    public int Position { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Claim? Claim { get; set; }
}
