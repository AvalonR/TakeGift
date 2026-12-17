using Microsoft.AspNetCore.Mvc.ModelBinding;
using TakeGift.Services;

namespace TakeGift.Binding;

/// <summary>
/// Binds decimal form values the same way on every server, whatever its OS culture.
/// The default binder uses the current culture, so on a comma-decimal machine (e.g. lt-LT)
/// a browser-submitted "129.99" was rejected as invalid.
/// </summary>
public sealed class InvariantDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var result = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (result == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, result);
        var raw = result.FirstValue;

        if (string.IsNullOrWhiteSpace(raw))
        {
            // Empty is a valid "no value" for decimal?; for decimal it is a required-value error.
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }
            else
            {
                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                    bindingContext.ModelMetadata.ModelBindingMessageProvider.ValueMustNotBeNullAccessor(raw ?? ""));
            }
            return Task.CompletedTask;
        }

        if (Money.TryParseEuros(raw, out var value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                bindingContext.ModelMetadata.ModelBindingMessageProvider.AttemptedValueIsInvalidAccessor(
                    raw, bindingContext.ModelMetadata.GetDisplayName()));
        }
        return Task.CompletedTask;
    }
}

/// <summary>Uses <see cref="InvariantDecimalModelBinder"/> for decimal and decimal? properties.</summary>
public sealed class InvariantDecimalModelBinderProvider : IModelBinderProvider
{
    private static readonly InvariantDecimalModelBinder Binder = new();

    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal) ? Binder : null;
}
