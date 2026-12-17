using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using TakeGift.Services;

namespace TakeGift.Tests;

/// <summary>Hosts the app as if the server's OS culture used a decimal comma (like lt-LT or de-DE).</summary>
public sealed class CommaCultureFactory : TakeGiftFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.AddTransient<IStartupFilter, CommaCultureStartupFilter>());
    }

    private sealed class CommaCultureStartupFilter : IStartupFilter
    {
        // Built from the invariant culture so the test also runs where ICU cultures are unavailable.
        private static readonly CultureInfo CommaCulture = CreateCommaCulture();

        private static CultureInfo CreateCommaCulture()
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NumberDecimalSeparator = ",";
            culture.NumberFormat.NumberGroupSeparator = ".";
            return CultureInfo.ReadOnly(culture);
        }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                CultureInfo.CurrentCulture = CommaCulture;
                CultureInfo.CurrentUICulture = CommaCulture;
                await nextMiddleware(context);
            });
            next(app);
        };
    }
}

/// <summary>Prices must bind the same way whatever the server's culture.</summary>
public class PriceCultureTests(CommaCultureFactory factory) : IClassFixture<CommaCultureFactory>
{
    [Theory]
    [InlineData("129.99", 12999)] // what a browser sends from <input type="number">
    [InlineData("12,50", 1250)]   // typed by hand with a decimal comma
    public async Task Price_binds_independent_of_server_culture(string price, int expectedCents)
    {
        var client = new WebClient(factory);
        var create = await client.PostFormAsync("/", "/?handler=Create", new Dictionary<string, string>
        {
            ["Input.Title"] = "Culture list",
            ["Input.OwnerName"] = "Hamza",
            ["Input.Occasion"] = "Birthday"
        });
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        var manage = create.Headers.Location!.ToString()[..43];

        var title = $"Item {Guid.NewGuid():N}";
        var add = await client.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = title,
            ["NewItem.Kind"] = "Concrete",
            ["NewItem.Price"] = price,
            ["NewItem.Quantity"] = "1",
            ["NewItem.Priority"] = "1"
        });

        Assert.Equal(HttpStatusCode.Redirect, add.StatusCode);
        Assert.Equal(expectedCents, factory.WithDb(db => db.GiftItems.Single(i => i.Title == title).PriceCents));
    }
}

public class MoneyParseTests
{
    [Theory]
    [InlineData("12.5", 12.5)]
    [InlineData("12,50", 12.5)]
    [InlineData(" 129.99 ", 129.99)]
    [InlineData("0", 0)]
    public void TryParseEuros_accepts_dot_or_comma(string input, double expected)
    {
        Assert.True(Money.TryParseEuros(input, out var euros));
        Assert.Equal((decimal)expected, euros);
    }

    [Theory]
    [InlineData("1,250.00")]
    [InlineData("1.250,00")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParseEuros_rejects_thousands_separators_and_junk(string? input)
    {
        Assert.False(Money.TryParseEuros(input, out _));
    }
}
