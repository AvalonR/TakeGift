using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TakeGift.Data;
using TakeGift.Models;
using TakeGift.Pages.Shared;
using TakeGift.Services;

namespace TakeGift.Pages.Manage;

/// <summary>
/// Owner page, reached only through the secret manage link.
/// Handles viewing, adding, editing, deleting, reordering and resetting claims.
/// </summary>
public class IndexModel(AppDbContext db) : PageModel
{
    public GiftList List { get; private set; } = null!;
    public IReadOnlyList<GiftItem> Items { get; private set; } = [];

    /// <summary>Add form, kept filled in when validation fails.</summary>
    public ItemInput NewItem { get; set; } = new();

    /// <summary>Item whose edit form is open with errors, and its values.</summary>
    public int? EditingItemId { get; private set; }
    public ItemInput? EditInput { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public bool JustCreated { get; private set; }

    public string PublicUrl => $"{Request.Scheme}://{Request.Host}/l/{List.PublicToken}";
    public string ManageUrl => $"{Request.Scheme}://{Request.Host}/m/{List.ManageToken}";
    public bool IsClosed => List.ClosedAt is not null;
    public bool CanAddItems => !IsClosed && List.Items.Count < ListRules.MaxItemsPerList;

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        // The URL is the owner's password: never leak it to linked shops, never cache it.
        Response.Headers["Referrer-Policy"] = "no-referrer";
        Response.Headers.CacheControl = "no-store";
    }

    public async Task<IActionResult> OnGetAsync(string token, bool created = false)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        JustCreated = created;
        return Page();
    }

    public async Task<IActionResult> OnPostAddItemAsync(string token, [Bind(Prefix = nameof(NewItem))] ItemInput newItem)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (IsClosed)
        {
            return ClosedConflict();
        }

        if (!CanAddItems)
        {
            ModelState.AddModelError(string.Empty, $"A list can hold at most {ListRules.MaxItemsPerList} items.");
        }

        if (!ModelState.IsValid)
        {
            NewItem = newItem;
            return Page();
        }

        var item = new GiftItem
        {
            GiftListId = List.Id,
            Position = List.Items.Count == 0 ? 0 : List.Items.Max(i => i.Position) + 1
        };
        newItem.ApplyTo(item);
        db.GiftItems.Add(item);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsItemLimitError(ex))
        {
            db.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, $"A list can hold at most {ListRules.MaxItemsPerList} items.");
            NewItem = newItem;
            return Page();
        }

        StatusMessage = $"Added “{item.Title}”.";
        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostUpdateItemAsync(string token, int itemId, [Bind(Prefix = "Edit")] ItemInput edit)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (IsClosed)
        {
            return ClosedConflict();
        }

        var item = List.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            EditingItemId = itemId;
            EditInput = edit;
            return Page();
        }

        edit.ApplyTo(item);
        await db.SaveChangesAsync();

        StatusMessage = $"Saved “{item.Title}”.";
        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostDeleteItemAsync(string token, int itemId)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (IsClosed)
        {
            return ClosedConflict();
        }

        var item = List.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        db.GiftItems.Remove(item); // the claim goes with it (cascade)
        await db.SaveChangesAsync();

        StatusMessage = $"Deleted “{item.Title}”.";
        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostMoveItemAsync(string token, int itemId, string direction)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (IsClosed)
        {
            return ClosedConflict();
        }

        var ordered = List.Items.Ordered().ToList();
        var index = ordered.FindIndex(i => i.Id == itemId);
        if (index < 0)
        {
            return NotFound();
        }

        var target = direction switch
        {
            "up" => index - 1,
            "down" => index + 1,
            _ => -1
        };

        if (direction is not ("up" or "down"))
        {
            return BadRequest();
        }

        if (target >= 0 && target < ordered.Count)
        {
            (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
            // Renumber so positions are unique and match what the owner sees.
            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].Position = i;
            }

            await db.SaveChangesAsync();
        }

        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostResetClaimAsync(string token, int itemId)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (IsClosed)
        {
            return ClosedConflict();
        }

        var item = List.Items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return NotFound();
        }

        if (item.Claim is not null)
        {
            db.Claims.Remove(item.Claim);
            await db.SaveChangesAsync();
            StatusMessage = $"“{item.Title}” is available again.";
        }

        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostCloseAsync(string token)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (List.ClosedAt is null)
        {
            List.ClosedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            StatusMessage = "List closed. It is now read-only.";
        }

        return RedirectToSelf(token);
    }

    public async Task<IActionResult> OnPostDeleteListAsync(string token, bool confirmDelete)
    {
        if (!await LoadAsync(token))
        {
            return NotFound();
        }

        if (!confirmDelete)
        {
            return BadRequest("Confirm deletion first.");
        }

        db.GiftLists.Remove(List); // items and claims go with it (cascade)
        await db.SaveChangesAsync();
        return Redirect("/");
    }

    /// <summary>Name the owner may see: shown for "owner" and "public", never for "hidden".</summary>
    public static string? ClaimerNameForOwner(Claim claim) =>
        claim.NameVisibility is ClaimNameVisibility.Owner or ClaimNameVisibility.Public
            ? claim.ClaimerName
            : null;

    private IActionResult ClosedConflict() =>
        StatusCode(StatusCodes.Status409Conflict, "This list is closed.");

    private static bool IsItemLimitError(DbUpdateException ex) =>
        ex.InnerException is SqliteException sqlite
        && sqlite.Message.Contains("at most 100 items", StringComparison.Ordinal);

    private async Task<bool> LoadAsync(string token)
    {
        var list = await db.FindByManageTokenAsync(token);
        if (list is null)
        {
            return false;
        }

        List = list;
        Items = list.Items.Ordered().ToList();
        return true;
    }

    private RedirectResult RedirectToSelf(string token) => Redirect($"/m/{token}");
}
