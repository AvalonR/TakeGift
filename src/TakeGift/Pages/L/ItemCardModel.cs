using TakeGift.Models;

namespace TakeGift.Pages.L;

/// <summary>View model for the _ItemCard partial on the public page.</summary>
public record ItemCardModel(GiftItem Item, string PublicToken, bool ClaimedByMe, bool ListClosed,
    int AvailableCount, int TotalCount, string? Message = null)
{
    public bool IsClaimed => Item.Claim is not null;

    /// <summary>Public responses only show a name the claimer chose to make public.</summary>
    public string? PublicClaimerName =>
        Item.Claim is { NameVisibility: ClaimNameVisibility.Public } claim ? claim.ClaimerName : null;
}
