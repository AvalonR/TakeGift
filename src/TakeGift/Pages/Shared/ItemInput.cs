using System.ComponentModel.DataAnnotations;
using TakeGift.Models;
using TakeGift.Services;

namespace TakeGift.Pages.Shared;

/// <summary>Form fields for adding or editing a gift item (TG-06, TG-07).</summary>
public class ItemInput : IValidatableObject
{
    public GiftItemKind Kind { get; set; } = GiftItemKind.Concrete;

    [Required(ErrorMessage = "Say what you would like.")]
    [StringLength(120)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Price for a concrete gift, budget for a direction. Euros, optional.</summary>
    [Range(0, 100_000, ErrorMessage = "Price must be between 0 and 100000.")]
    [Display(Name = "Price (€)")]
    public decimal? Price { get; set; }

    [Range(ListRules.MinQuantity, ListRules.MaxQuantity, ErrorMessage = "Quantity must be 1-99.")]
    public int Quantity { get; set; } = 1;

    [Range(0, 2)]
    public int Priority { get; set; } = 1;

    [StringLength(500)]
    [Display(Name = "Link")]
    public string? Url { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Price is { } price && decimal.Round(price, 2) != price)
        {
            yield return new ValidationResult("Price can have at most two decimal places.", [nameof(Price)]);
        }

        if (!string.IsNullOrWhiteSpace(Url)
            && !(Uri.TryCreate(Url.Trim(), UriKind.Absolute, out var uri)
                 && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
        {
            yield return new ValidationResult("Link must start with http:// or https://", [nameof(Url)]);
        }

        if (!Enum.IsDefined(Kind))
        {
            yield return new ValidationResult("Unknown item type.", [nameof(Kind)]);
        }
    }

    public void ApplyTo(GiftItem item)
    {
        item.Kind = Kind;
        item.Title = Title.Trim();
        item.PriceCents = Price is null ? 0 : Money.ToCents(Price.Value);
        item.Quantity = Quantity;
        item.Priority = Priority;
        item.Url = string.IsNullOrWhiteSpace(Url) ? null : Url.Trim();
        item.Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim();
    }

    public static ItemInput From(GiftItem item) => new()
    {
        Kind = item.Kind,
        Title = item.Title,
        Price = item.PriceCents == 0 ? null : Money.ToEuros(item.PriceCents),
        Quantity = item.Quantity,
        Priority = item.Priority,
        Url = item.Url,
        Note = item.Note
    };
}
