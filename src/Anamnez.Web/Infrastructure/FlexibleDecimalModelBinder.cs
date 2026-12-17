using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Anamnez.Web.Infrastructure;

public sealed class FlexibleDecimalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var modelType = context.Metadata.UnderlyingOrModelType;
        if (modelType == typeof(decimal))
        {
            return new FlexibleDecimalModelBinder();
        }

        return null;
    }
}

public sealed class FlexibleDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);
        var raw = valueResult.FirstValue?.Trim();

        if (string.IsNullOrEmpty(raw))
        {
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
            {
                bindingContext.Result = ModelBindingResult.Success(null);
            }

            return Task.CompletedTask;
        }

        var normalized = NormalizeDecimalInput(raw);
        if (decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed))
        {
            bindingContext.Result = ModelBindingResult.Success(parsed);
            return Task.CompletedTask;
        }

        bindingContext.ModelState.TryAddModelError(
            bindingContext.ModelName,
            "Geçerli bir sayısal değer giriniz (örnek: 4,30 veya 4.30).");
        return Task.CompletedTask;
    }

    private static string NormalizeDecimalInput(string raw)
    {
        var compact = raw.Replace(" ", string.Empty);
        var lastComma = compact.LastIndexOf(',');
        var lastDot = compact.LastIndexOf('.');

        if (lastComma >= 0 && lastDot >= 0)
        {
            return lastComma > lastDot
                ? compact.Replace(".", string.Empty).Replace(',', '.')
                : compact.Replace(",", string.Empty);
        }

        if (lastComma >= 0)
        {
            return compact.Replace(',', '.');
        }

        return compact;
    }
}
