using System.Net;
using Microsoft.EntityFrameworkCore;
using TakeGift.Models;

namespace TakeGift.Tests;

/// <summary>End-to-end HTTP tests for list creation, wish management and claiming against the real app.</summary>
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

    // Creating lists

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

    // Manage page access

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

    // Adding wishes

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

    // Editing and deleting wishes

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

    // Reordering wishes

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

    // Public page and claiming

    [Fact]
    public async Task Claiming_an_item_greys_it_out_for_everyone()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner);
        var id = await AddItemAsync(owner, manage, "Lamp");

        var response = await ClaimAsync(new WebClient(factory), pub, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Claimed by you", body);
        Assert.Contains("id=\"availability\" hx-swap-oob=\"true\"", body);
        Assert.Contains("0 of 1 still available", body);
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

    // Undo claim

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

    // Claimer name visibility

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

    // Owner reset claim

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

    // Close and delete list

    [Fact]
    public async Task Closing_a_list_makes_it_read_only_for_owner_and_guests()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Closing list");
        var claimed = await AddItemAsync(owner, manage, "Already claimed");
        var free = await AddItemAsync(owner, manage, "Still free");
        var claimer = new WebClient(factory);
        await ClaimAsync(claimer, pub, claimed);

        var close = await owner.PostFormAsync(manage, $"{manage}?handler=Close", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, close.StatusCode);

        var token = manage[3..];
        Assert.NotNull(factory.WithDb(db => db.GiftLists.Single(l => l.ManageToken == token).ClosedAt));
        Assert.Contains("This list is closed and read-only", await owner.GetHtmlAsync(manage));
        Assert.Contains("This list is closed", await new WebClient(factory).GetHtmlAsync(pub));

        // A guest cannot claim or undo while the list is closed.
        var guestClaim = await ClaimAsync(new WebClient(factory), pub, free);
        Assert.Contains("This list is closed.", await guestClaim.Content.ReadAsStringAsync());
        var guestUnclaim = await claimer.PostFormAsync(pub, $"{pub}?handler=Unclaim&itemId={claimed}",
            new Dictionary<string, string>(), htmx: true);
        Assert.Contains("This list is closed.", await guestUnclaim.Content.ReadAsStringAsync());
        Assert.Single(factory.WithDb(db => db.Claims.Where(c => c.GiftItemId == claimed).ToList()));

        // Every owner mutation is refused.
        var add = await owner.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = "Too late",
            ["NewItem.Quantity"] = "1"
        });
        var edit = await owner.PostFormAsync(manage, $"{manage}?handler=UpdateItem&itemId={free}", new Dictionary<string, string>
        {
            ["Edit.Title"] = "Changed",
            ["Edit.Quantity"] = "1"
        });
        var deleteItem = await owner.PostFormAsync(manage, $"{manage}?handler=DeleteItem&itemId={free}", new Dictionary<string, string>());
        var move = await owner.PostFormAsync(manage, $"{manage}?handler=MoveItem&itemId={free}&direction=up", new Dictionary<string, string>());
        var reset = await owner.PostFormAsync(manage, $"{manage}?handler=ResetClaim&itemId={claimed}", new Dictionary<string, string>());

        Assert.All(new[] { add, edit, deleteItem, move, reset },
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal("Still free", factory.WithDb(db => db.GiftItems.Single(i => i.Id == free).Title));
        Assert.True(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == claimed)));

        // Closing again is harmless.
        var again = await owner.PostFormAsync(manage, $"{manage}?handler=Close", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_list_requires_confirmation_and_removes_its_data()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Delete me");
        var id = await AddItemAsync(owner, manage, "With a claim");
        await ClaimAsync(new WebClient(factory), pub, id);

        var unconfirmed = await owner.PostFormAsync(manage, $"{manage}?handler=DeleteList",
            new Dictionary<string, string> { ["confirmDelete"] = "false" });
        Assert.Equal(HttpStatusCode.BadRequest, unconfirmed.StatusCode);
        Assert.True(factory.WithDb(db => db.GiftItems.Any(i => i.Id == id)));

        var confirmed = await owner.PostFormAsync(manage, $"{manage}?handler=DeleteList",
            new Dictionary<string, string> { ["confirmDelete"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        Assert.Equal("/", confirmed.Headers.Location!.ToString());

        var token = manage[3..];
        Assert.Null(factory.WithDb(db => db.GiftLists.FirstOrDefault(l => l.ManageToken == token)));
        Assert.False(factory.WithDb(db => db.GiftItems.Any(i => i.Id == id)));
        Assert.False(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));

        Assert.Equal(HttpStatusCode.NotFound, (await new WebClient(factory).GetAsync(pub)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await new WebClient(factory).GetAsync(manage)).StatusCode);
    }

    [Fact]
    public async Task Public_and_claim_responses_are_never_cached()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Cache headers");
        var id = await AddItemAsync(owner, manage, "Fresh");

        var page = await new WebClient(factory).GetAsync(pub);
        Assert.True(page.Headers.CacheControl?.NoStore);

        var claim = await ClaimAsync(new WebClient(factory), pub, id);
        Assert.True(claim.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Price_with_more_than_two_decimal_places_is_rejected()
    {
        var owner = new WebClient(factory);
        var (manage, _) = await CreateListAsync(owner, "Too precise");

        var response = await owner.PostFormAsync(manage, $"{manage}?handler=AddItem", new Dictionary<string, string>
        {
            ["NewItem.Title"] = "Too precise gift",
            ["NewItem.Price"] = "1.999",
            ["NewItem.Quantity"] = "1",
            ["NewItem.Priority"] = "1"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Price can have at most two decimal places.", await response.Content.ReadAsStringAsync());
        Assert.False(factory.WithDb(db => db.GiftItems.Any(i => i.Title == "Too precise gift")));
    }

    [Theory]
    [InlineData("99")]
    [InlineData("NotAValue")]
    public async Task Claim_with_invalid_visibility_is_rejected_without_saving(string visibility)
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Bad visibility");
        var id = await AddItemAsync(owner, manage, "Visibility test");

        var response = await new WebClient(factory).PostFormAsync(pub, $"{pub}?handler=Claim&itemId={id}",
            new Dictionary<string, string> { ["input.Name"] = "Mallory", ["input.Visibility"] = visibility }, htmx: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Choose a valid option for who may see your name.", await response.Content.ReadAsStringAsync());
        Assert.False(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));
    }

    [Fact]
    public async Task Concurrent_claims_leave_exactly_one_claim()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Race via HTTP");
        var id = await AddItemAsync(owner, manage, "One winner");

        var first = new WebClient(factory);
        var second = new WebClient(factory);
        var responses = await Task.WhenAll(ClaimAsync(first, pub, id), ClaimAsync(second, pub, id));
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync()));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Single(bodies, body => body.Contains("Claimed. Only you can undo this"));
        Assert.Single(bodies, body => body.Contains("already claimed") || body.Contains("claimed this a moment ago"));
        Assert.Single(factory.WithDb(db => db.Claims.Where(c => c.GiftItemId == id).ToList()));
    }

    [Fact]
    public async Task Antiforgery_cookie_is_session_only()
    {
        var response = await new WebClient(factory).GetAsync("/");

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("TakeGift.Antiforgery="));
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("max-age=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Stale_antiforgery_token_redirects_back_instead_of_400()
    {
        var owner = new WebClient(factory);
        var (manage, pub) = await CreateListAsync(owner, "Stale form");
        var id = await AddItemAsync(owner, manage, "Reset after refresh");
        await ClaimAsync(new WebClient(factory), pub, id);

        var reset = await owner.PostFormWithTokenAsync($"{manage}?handler=ResetClaim&itemId={id}",
            new Dictionary<string, string>(), "stale-invalid-token");

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Equal($"{manage}?notice=expired", reset.Headers.Location!.ToString());
        Assert.True(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));

        var noticePage = await owner.GetHtmlAsync($"{manage}?notice=expired");
        Assert.Contains("This page had expired security token", noticePage);

        // A fresh GET page yields a valid token and the retried action succeeds.
        var retried = await owner.PostFormAsync($"{manage}?notice=expired",
            $"{manage}?handler=ResetClaim&itemId={id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, retried.StatusCode);
        Assert.False(factory.WithDb(db => db.Claims.Any(c => c.GiftItemId == id)));
    }

    [Fact]
    public async Task Database_trigger_refuses_a_101st_item()
    {
        var owner = new WebClient(factory);
        var (manage, _) = await CreateListAsync(owner, "Hard cap");
        var token = manage[3..];
        var listId = factory.WithDb(db => db.GiftLists.Single(l => l.ManageToken == token).Id);
        factory.WithDb(db =>
        {
            db.GiftItems.AddRange(Enumerable.Range(0, 100).Select(n => new GiftItem
            {
                GiftListId = listId, Title = $"Seeded {n}", Position = n
            }));
            return db.SaveChanges();
        });

        var ex = Record.Exception(() => factory.WithDb(db =>
        {
            db.GiftItems.Add(new GiftItem { GiftListId = listId, Title = "Overflow", Position = 100 });
            return db.SaveChanges();
        }));

        Assert.IsType<DbUpdateException>(ex);
        Assert.Equal(100, factory.WithDb(db => db.GiftItems.Count(i => i.GiftListId == listId)));
    }
}
