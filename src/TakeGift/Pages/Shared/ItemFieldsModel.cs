using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TakeGift.Pages.Shared;

/// <summary>View model for the _ItemFields partial: one item form, under a name prefix.</summary>
public record ItemFieldsModel(string Prefix, string IdSuffix, ItemInput Input, ModelStateDictionary ModelState)
{
    public string Name(string field) => $"{Prefix}.{field}";
    public string Id(string field) => $"{Prefix}_{field}_{IdSuffix}";

    public string? Error(string field) =>
        ModelState.TryGetValue(Name(field), out var entry) && entry.Errors.Count > 0
            ? entry.Errors[0].ErrorMessage
            : null;
}
