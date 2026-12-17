namespace TakeGift.Services;

/// <summary>Limits agreed in docs/contract.md.</summary>
public static class ListRules
{
    public const int MaxItemsPerList = 100;
    public const int MinQuantity = 1;
    public const int MaxQuantity = 99;
    public const int MaxPriceCents = 10_000_000; // €100,000, a sanity cap
}
