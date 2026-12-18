using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Anamnez.Web.Infrastructure;

public sealed class FlexibleDecimalModelBinder : IModelBinderProvider, IModelBinder
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal) ? this : null;

    public Task BindModelAsync(ModelBindingContext context)
    {
        var key = context.ModelName;
        var value = context.ValueProvider.GetValue(key);
        if (value == ValueProviderResult.None) return Task.CompletedTask;
        context.ModelState.SetModelValue(key, value);
        // Tek nokta da virgül de ondalık ayırıcıdır; binlik nokta (1.250) yanlış okunmasın diye reddedilir.
        var text = value.FirstValue?.Trim().Replace(" ", "") ?? "";
        if (Regex.IsMatch(text, @"^[+-]?[1-9]\d{0,2}(\.\d{3})+$"))
        {
            context.ModelState.AddModelError(key, "Binlik ayırıcı kullanmayın (örnek: 1250 veya 1250,50).");
            return Task.CompletedTask;
        }
        if (text.Contains(',') && text.Contains('.'))
            text = text.Replace(text.LastIndexOf(',') > text.LastIndexOf('.') ? "." : ",", "");
        const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        if (decimal.TryParse(text.Replace(',', '.'), style, CultureInfo.InvariantCulture, out var number))
            context.Result = ModelBindingResult.Success(number);
        else if (text == "" && context.ModelMetadata.IsReferenceOrNullableType)
            context.Result = ModelBindingResult.Success(null);
        else context.ModelState.AddModelError(key, "Geçerli bir sayı girin (örnek: 3,5 veya 3.5).");
        return Task.CompletedTask;
    }
}
