using Microsoft.EntityFrameworkCore;
using TakeGift.Data;
using TakeGift.Models;

namespace TakeGift.Services;

public static class ListQueries
{
    public static Task<GiftList?> FindByManageTokenAsync(this AppDbContext db, string? token) =>
        TokenGenerator.IsWellFormed(token)
            ? WithItems(db).FirstOrDefaultAsync(l => l.ManageToken == token)
            : Task.FromResult<GiftList?>(null);

    public static Task<GiftList?> FindByPublicTokenAsync(this AppDbContext db, string? token) =>
        TokenGenerator.IsWellFormed(token)
            ? WithItems(db).FirstOrDefaultAsync(l => l.PublicToken == token)
            : Task.FromResult<GiftList?>(null);

    /// <summary>Display order: position first, then priority (most wanted first).</summary>
    public static IEnumerable<GiftItem> Ordered(this IEnumerable<GiftItem> items) =>
        items.OrderBy(i => i.Position).ThenByDescending(i => i.Priority).ThenBy(i => i.Id);

    public static long TotalCents(this IEnumerable<GiftItem> items) =>
        items.Sum(i => Money.LineTotal(i.PriceCents, i.Quantity));

    private static IQueryable<GiftList> WithItems(AppDbContext db) =>
        db.GiftLists.Include(l => l.Items).ThenInclude(i => i.Claim);
}
