namespace TakeGift.Models;

/// <summary>
/// What the list owner asks for: a specific gift, or a direction
/// ("something for the kitchen, under 30 EUR") that leaves the choice to the giver.
/// </summary>
public enum GiftItemKind
{
    Concrete = 0,
    Direction = 1
}
