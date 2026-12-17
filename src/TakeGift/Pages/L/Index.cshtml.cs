using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using TakeGift.Data;
using TakeGift.Models;
using TakeGift.Services;

namespace TakeGift.Pages.L;

/// <summary>
/// Public list page, reached through the shared link. No account needed.
/// TG-09 view, TG-10 claim, TG-11 undo own claim, TG-12 name visibility.
/// </summary>
public class IndexModel(AppDbContext db) : PageModel
{
    public GiftList List { get; private set; } = null!;
    public IReadOnlyList<GiftItem> Items { get; private set; } = [];
    public string? VisitorToken { get; private set; }

    public bool IsClosed => List.ClosedAt is not null;

    public async Task<IActionResult> OnGetAsync(string token)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        VisitorToken = VisitorCookie.Read(Request);
        return Page();
    }

    public async Task<IActionResult> OnPostClaimAsync(string token, int itemId, ClaimInput input)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        var item = List.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        VisitorToken = VisitorCookie.Read(Request);

        if (IsClosed)
        {
            return Card(item, "This list is closed.");
        }

        if (item.Claim is not null)
        {
            // Conflict: answer 200 with the already-claimed card so htmx swaps it in.
            return Card(item, ClaimedByMe(item) ? null : "Someone else already claimed this.");
        }

        if (!ModelState.IsValid)
        {
            return Card(item, "Your name can be at most 80 characters.");
        }

        VisitorToken = VisitorCookie.GetOrCreate(HttpContext);
        var name = string.IsNullOrWhiteSpace(input.Name) ? null : input.Name.Trim();
        var claim = new Claim
        {
            GiftItemId = item.Id,
            ClaimerName = name,
            // Without a name there is nothing to show, so store it as hidden.
            NameVisibility = name is null ? ClaimNameVisibility.Hidden : input.Visibility,
            ClaimerToken = VisitorToken
        };
        db.Claims.Add(claim);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Lost the race: the unique index on gift_item_id rejected a second claim.
            db.ChangeTracker.Clear();
            await LoadAsync(token);
            var fresh = List.Items.First(i => i.Id == itemId);
            return Card(fresh, "Someone else claimed this a moment ago.");
        }

        item.Claim = claim;
        return Card(item, "Claimed. Only you can undo this, from this browser.");
    }

    public async Task<IActionResult> OnPostUnclaimAsync(string token, int itemId)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        var item = List.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        VisitorToken = VisitorCookie.Read(Request);

        if (item.Claim is null)
        {
            return Card(item, null);
        }

        if (!ClaimedByMe(item) || IsClosed)
        {
            return Card(item, "Only the person who claimed this can undo it.");
        }

        db.Claims.Remove(item.Claim);
        await db.SaveChangesAsync();
        item.Claim = null;
        return Card(item, "Your claim was removed.");
    }

    public ItemCardModel CardFor(GiftItem item, string? message = null) =>
        new(item, List.PublicToken, ClaimedByMe(item), IsClosed, message);

    private bool ClaimedByMe(GiftItem item) =>
        VisitorToken is not null && item.Claim?.ClaimerToken == VisitorToken;

    /// <summary>htmx gets just the card; a plain form post goes back to the page.</summary>
    private IActionResult Card(GiftItem item, string? message)
    {
        if (Request.Headers.ContainsKey("HX-Request"))
        {
            return Partial("_ItemCard", CardFor(item, message));
        }

        return Redirect($"/l/{List.PublicToken}#item-{item.Id}");
    }

    private async Task<bool> LoadAsync(string token)
    {
        var list = await db.FindByPublicTokenAsync(token);
        if (list is null)
        {
            return false;
        }

        List = list;
        Items = list.Items.Ordered().ToList();
        return true;
    }

    public class ClaimInput
    {
        [StringLength(80)]
        public string? Name { get; set; }

        public ClaimNameVisibility Visibility { get; set; } = ClaimNameVisibility.Hidden;
    }
}
