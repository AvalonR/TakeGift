using System.Globalization;

namespace TakeGift.Services;

/// <summary>Prices are stored as integer cents in EUR.</summary>
public static class Money
{
    private static readonly CultureInfo Display = CultureInfo.InvariantCulture;

    /// <summary>1250 → "€12.50".</summary>
    public static string Format(long cents) =>
        "€" + (cents / 100m).ToString("0.00", Display);

    /// <summary>
    /// Parses euros typed in a form, independent of the server's culture: "12.5" and "12,50" both mean 12.50.
    /// Browsers send number inputs with a dot; a comma is accepted for anyone typing by hand.
    /// Thousands separators are rejected, so "1,250" is never read as 1250.
    /// </summary>
    public static bool TryParseEuros(string? input, out decimal euros)
    {
        euros = 0;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim().Replace(',', '.');
        return decimal.TryParse(normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out euros);
    }

    /// <summary>Euros → cents, rounded to the nearest cent.</summary>
    public static int ToCents(decimal euros) =>
        (int)Math.Round(euros * 100m, MidpointRounding.AwayFromZero);

    /// <summary>Cents → euros for pre-filling an edit form.</summary>
    public static decimal ToEuros(int cents) => cents / 100m;

    /// <summary>Line total: price times quantity.</summary>
    public static long LineTotal(int priceCents, int quantity) => (long)priceCents * quantity;
}
