namespace TakeGift.Models;

public class Claim
{
    public int Id { get; set; }
    public int GiftItemId { get; set; }
    public GiftItem? GiftItem { get; set; }

    public string? ClaimerName { get; set; }
    public ClaimNameVisibility NameVisibility { get; set; } = ClaimNameVisibility.Hidden;

    /// <summary>Opaque cookie token that lets this visitor undo the claim.</summary>
    public string ClaimerToken { get; set; } = string.Empty;

    public DateTimeOffset ClaimedAt { get; set; } = DateTimeOffset.UtcNow;
}
