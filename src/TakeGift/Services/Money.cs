using System.Globalization;

namespace TakeGift.Services;

/// <summary>Prices are stored as integer cents in EUR.</summary>
public static class Money
{
    private static readonly CultureInfo Display = CultureInfo.InvariantCulture;

    /// <summary>1250 → "€12.50".</summary>
    public static string Format(long cents) =>
        "€" + (cents / 100m).ToString("0.00", Display);

    /// <summary>Euros typed in a form (e.g. 12.5 or 12,50) → cents, rounded to the nearest cent.</summary>
    public static int ToCents(decimal euros) =>
        (int)Math.Round(euros * 100m, MidpointRounding.AwayFromZero);

    /// <summary>Cents → euros for pre-filling an edit form.</summary>
    public static decimal ToEuros(int cents) => cents / 100m;

    /// <summary>Line total: price times quantity.</summary>
    public static long LineTotal(int priceCents, int quantity) => (long)priceCents * quantity;
}
