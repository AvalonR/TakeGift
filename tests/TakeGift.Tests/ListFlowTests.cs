using System.Net;
using Microsoft.EntityFrameworkCore;
using TakeGift.Models;

namespace TakeGift.Tests;

/// <summary>End-to-end HTTP tests for TG-04 to TG-13 against the real app.</summary>
public class ListFlowTests(TakeGiftFactory factory) : IClassFixture<TakeGiftFactory>
{
    private const string Unknown = "0123456789abcdef0123456789abcdef01234567";

    private async Task<(string Manage, string Public)> CreateListAsync(WebClient client, string title = "Birthday")
    {
        var response = await client.PostFormAsync("/", "/?handler=Create", new Dictionary<string, string>
        {
            ["Input.Title"] = title,
            ["Input.OwnerName"] = "Hamza",
            ["Input.Occasion"] = "Birthday"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.Matches("^/m/[0-9a-f]{40}\\?created=true$", location);

        var manageToken = location[3..43];
        var publicToken = factory.WithDb(db => db.GiftLists.Single(l => l.ManageToken == manageToken).PublicToken);
        return ($"/m/{manageToken}", $"/l/{publicToken}");
    }

    private async Task<int> AddItemAsync(WebClient client, string manage, string title,
        string? price = null, GiftItemKind kind = GiftItemKind.Concrete)
    {
        var fields = new Dictionary<string, string>
        {
            ["NewItem.Title"] = title,
            ["NewItem.Kind"] = kind.ToString(),
            ["NewItem.Quantity"] = "1",
            ["NewItem.Priority"] = "1"
        };
        if (price is not null)
        {
            fields["NewItem.Price"] = price;
        }

        var response = await client.PostFormAsync(manage, $"{manage}?handler=AddItem", fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return factory.WithDb(db => db.GiftItems.Where(i => i.Title == title).Max(i => i.Id));
    }

    private Task<HttpResponseMessage> ClaimAsync(WebClient client, string pub, int itemId,
        string? name = null, string visibility = "Hidden") =>
        client.PostFormAsync(pub, $"{pub}?handler=Claim&itemId={itemId}", new Dictionary<string, string>
        {
            ["input.Name"] = name ?? "",
            ["input.Visibility"] = visibility
        }, htmx: true);

    // TG-04

    [Fact]
    public async Task Creating_a_list_stores_distinct_tokens_and_redirects_to_manage()
    {
        var client = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(client, "Tokens list");

        Assert.NotEqual(manage[3..], pub[3..]);
        var html = await client.GetHtmlAsync(manage + "?created=true");
        Assert.Contains("Save your manage link", html);
        Assert.Contains(pub, html);
    }

    [Fact]
    public async Task Creating_a_list_without_a_title_shows_an_error()
    {
        var client = new WebClient(factory);
        var response = await client.PostFormAsync("/", "/?handler=Create", new Dictionary<string, string>
        {
            ["Input.Title"] = "",
            ["Input.OwnerName"] = "Hamza"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Give the list a title.", await response.Content.ReadAsStringAsync());
    }

    // TG-05

    [Theory]
    [InlineData("/m/" + Unknown)]
    [InlineData("/l/" + Unknown)]
    [InlineData("/m/not-a-token")]
    [InlineData("/l/not-a-token")]
    public async Task Unknown_tokens_return_404(string url)
    {
        var response = await new WebClient(factory).GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Manage_page_is_never_sent_as_a_referrer()
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);

        var response = await client.GetAsync(manage);

        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Public_link_does_not_open_the_manage_page()
    {
        var client = new WebClient(factory);
        var (_, pub) = await CreateListAsync(client);

        var response = await client.GetAsync("/m/" + pub[3..]);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // TG-06

    [Fact]
    public async Task Adding_items_stores_price_in_cents_and_direction_kind()
    {
        var client = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(client);

        var concrete = await AddItemAsync(client, manage, "Headphones", "129.99");
        var direction = await AddItemAsync(client, manage, "Something for the kitchen", "30", GiftItemKind.Direction);

        var items = factory.WithDb(db => db.GiftItems.Where(i => i.Id == concrete || i.Id == direction)
            .OrderBy(i => i.Id).ToList());
        Assert.Equal(12999, items[0].PriceCents);
        Assert.Equal(GiftItemKind.Concrete, items[0].Kind);
        Assert.Equal(GiftItemKind.Direction, items[1].Kind);
        Assert.True(items[1].Position > items[0].Position);

        var html = await client.GetHtmlAsync(pub);
        Assert.Contains("Idea, your choice", html);
        Assert.Contains("129.99", html);
    }

    [Fact]
    public async Task Adding_an_item_with_a_non_http_link_is_rejected()
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);

        var response = await client.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = "Bad link",
            ["NewItem.Url"] = "javascript:alert(1)",
            ["NewItem.Quantity"] = "1"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("http:// or https://", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, factory.WithDb(db => db.GiftItems.Count(i => i.Title == "Bad link")));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("100")]
    public async Task Quantity_outside_1_to_99_is_rejected(string quantity)
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);

        var response = await client.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = "Too many " + quantity,
            ["NewItem.Quantity"] = quantity
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Quantity must be 1-99.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_list_holds_at_most_100_items()
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);
        factory.WithDb(db =>
        {
            var list = db.GiftLists.Single(l => l.ManageToken == manage.Substring(3));
            db.GiftItems.AddRange(Enumerable.Range(0, 100).Select(n => new GiftItem
            {
                GiftListId = list.Id, Title = $"Item {n}", Position = n
            }));
            return db.SaveChanges();
        });

        var response = await client.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = "One too many",
            ["NewItem.Quantity"] = "1"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, factory.WithDb(db => db.GiftItems.Count(i => i.Title == "One too many")));
    }

    // TG-07

    [Fact]
    public async Task Editing_and_deleting_an_item()
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);
        var id = await AddItemAsync(client, manage, "Mug", "8");

        var edit = await client.PostFormAsync(manage, $"{manage}?handler=UpdateItem&itemId={id}", new Dictionary<string, string>
        {
            ["Edit.Title"] = "Big mug",
            ["Edit.Price"] = "9.50",
            ["Edit.Quantity"] = "2",
            ["Edit.Priority"] = "2"
        });
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        var item = factory.WithDb(db => db.GiftItems.Single(i => i.Id == id));
        Assert.Equal(("Big mug", 950, 2, 2), (item.Title, item.PriceCents, item.Quantity, item.Priority));

        var delete = await client.PostFormAsync(manage, $"{manage}?handler=DeleteItem&itemId={id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, delete.StatusCode);
        Assert.False(factory.WithDb(db => db.GiftItems.Any(i => i.Id == id)));
    }

    [Fact]
    public async Task An_item_from_another_list_cannot_be_edited()
    {
        var client = new WebClient(factory);
        var (manageA, _) = await CreateListAsync(client, "List A");
        var (manageB, _) = await CreateListAsync(client, "List B");
        var itemOfA = await AddItemAsync(client, manageA, "Belongs to A");

        var response = await client.PostFormAsync(manageB, $"{manageB}?handler=DeleteItem&itemId={itemOfA}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(factory.WithDb(db => db.GiftItems.Any(i => i.Id == itemOfA)));
    }

    // TG-08

    [Fact]
    public async Task Moving_an_item_up_swaps_it_with_the_one_above()
    {
        var client = new WebClient(factory);
        var (manage, _) = await CreateListAsync(client);
        var first = await AddItemAsync(client, manage, "First");
        var second = await AddItemAsync(client, manage, "Second");
        var third = await AddItemAsync(client, manage, "Third");

        await client.PostFormAsync(manage, $"{manage}?handler=MoveItem&itemId={third}&direction=up", new Dictionary<string, string>());

        var order = factory.WithDb(db => db.GiftItems.Where(i => i.Id == first || i.Id == second || i.Id == third)
            .OrderBy(i => i.Position).Select(i => i.Id).ToList());
        Assert.Equal([first, third, second], order);
    }

    // TG-09, TG-10

    [Fact]
    public async Task Claiming_an_item_greys_it_out_for_everyone()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Lamp");

        var response = await ClaimAsync(new WebClient(factory), pub, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Claimed by you", await response.Content.ReadAsStringAsync());
        var otherVisitor = await new WebClient(factory).GetHtmlAsync(pub);
        Assert.Contains($"id=\"item-{id}\" class=\"card border border-base-300 bg-base-200 opacity-70\" data-claimed=\"true\"", otherVisitor);
    }

    [Fact]
    public async Task A_second_claim_gets_the_claimed_card_with_status_200()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Only one");

        await ClaimAsync(new WebClient(factory), pub, id);
        var second = await ClaimAsync(new WebClient(factory), pub, id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Contains("Someone else already claimed this.", await second.Content.ReadAsStringAsync());
        Assert.Equal(1, factory.WithDb(db => db.Claims.Count(c => c.GiftItemId == id)));
    }

    [Fact]
    public async Task Database_refuses_two_claims_on_one_item()
    {
        var owner = new WebClient(factory);
        var (manage, _) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Race");

        var ex = Record.Exception(() => factory.WithDb(db =>
        {
            db.Claims.Add(new Claim { GiftItemId = id, ClaimerToken = "a" });
            db.Claims.Add(new Claim { GiftItemId = id, ClaimerToken = "b" });
            return db.SaveChanges();
        }));

        Assert.IsType<DbUpdateException>(ex);
    }

    [Fact]
    public async Task Claiming_sets_an_http_only_visitor_cookie()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Cookie test");

        var response = await ClaimAsync(new WebClient(factory), pub, id);

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("takegift_visitor="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    // TG-11

    [Fact]
    public async Task Only_the_claimer_can_undo_a_claim()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Undo me");
        var claimer = new WebClient(factory);
        await ClaimAsync(claimer, pub, id);

        var stranger = await new WebClient(factory).PostFormAsync(pub, $"{pub}?handler=Unclaim&itemId={id}",
            new Dictionary<string, string>(), htmx: true);
        Assert.Contains("Only the person who claimed this can undo it.", await stranger.Content.ReadAsStringAsync());
        Assert.True(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));

        var own = await claimer.PostFormAsync(pub, $"{pub}?handler=Unclaim&itemId={id}",
            new Dictionary<string, string>(), htmx: true);
        Assert.Contains("Your claim was removed.", await own.Content.ReadAsStringAsync());
        Assert.False(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));
    }

    // TG-12

    [Theory]
    [InlineData("Hidden", false, false)]
    [InlineData("Owner", false, true)]
    [InlineData("Public", true, true)]
    public async Task Claimer_name_is_shown_only_where_the_claimer_allowed(string visibility, bool onPublicPage, bool onManagePage)
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Name test " + visibility);
        var name = "Claimer" + visibility;

        await ClaimAsync(new WebClient(factory), pub, id, name, visibility);

        Assert.Equal(onPublicPage, (await new WebClient(factory).GetHtmlAsync(pub)).Contains(name));
        Assert.Equal(onManagePage, (await owner.GetHtmlAsync(manage)).Contains(name));
    }

    // TG-13

    [Fact]
    public async Task Owner_can_reset_a_claim()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Reset me");
        await ClaimAsync(new WebClient(factory), pub, id);

        var response = await owner.PostFormAsync(manage, $"{manage}?handler=ResetClaim&itemId={id}", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));
    }
}
