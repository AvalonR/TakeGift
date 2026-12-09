namespace TakeGift.Models;

public class GiftList
{
    public int Id { get; set; }
    public string PublicToken { get; set; } = string.Empty;
    public string ManageToken { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Occasion { get; set; }
    public DateOnly? OccasionDate { get; set; }
    public string? Note { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }

    public List<GiftItem> Items { get; set; } = new();
}
