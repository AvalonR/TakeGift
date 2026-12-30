using TakeGift.Services;

namespace TakeGift.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData(0, "€0.00")]
    [InlineData(5, "€0.05")]
    [InlineData(1250, "€12.50")]
    [InlineData(12999, "€129.99")]
    public void Format_shows_two_decimals(long cents, string expected)
    {
        Assert.Equal(expected, Money.Format(cents));
    }

    [Theory]
    [InlineData("12.5", 1250)]
    [InlineData("129.99", 12999)]
    [InlineData("0.005", 1)]
    [InlineData("0", 0)]
    public void ToCents_rounds_to_the_nearest_cent(string euros, int expected)
    {
        Assert.Equal(expected, Money.ToCents(decimal.Parse(euros, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void LineTotal_multiplies_by_quantity()
    {
        Assert.Equal(3750, Money.LineTotal(1250, 3));
    }
}
