using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetKlinik;

/// <summary>
/// Formlardaki ondalık sayılar (kilo, ücret) için model bağlayıcı.
/// Türkçede ondalık ayırıcı virgüldür ("4,5 kg"). Varsayılan bağlayıcı virgülü binlik ayırıcı sayıp
/// "4,5" değerini 45 olarak okuyordu. Bu bağlayıcı hem "4,5" hem "4.5" yazımını 4,5 olarak okur.
/// </summary>
public class OndalikSayiBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext ctx)
    {
        var deger = ctx.ValueProvider.GetValue(ctx.ModelName);
        if (deger == ValueProviderResult.None) return Task.CompletedTask;
        ctx.ModelState.SetModelValue(ctx.ModelName, deger);

        var metin = deger.FirstValue?.Trim();
        if (string.IsNullOrEmpty(metin)) return Task.CompletedTask; // boşsa [Required] kuralı karar verir

        // Binlik ayırıcı kabul edilmez: tek bir ondalık ayırıcı (virgül veya nokta) olabilir.
        var normal = metin.Replace(',', '.');
        var tur = Nullable.GetUnderlyingType(ctx.ModelType) ?? ctx.ModelType;
        const NumberStyles stil = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

        if (tur == typeof(decimal) && decimal.TryParse(normal, stil, CultureInfo.InvariantCulture, out var d))
            ctx.Result = ModelBindingResult.Success(d);
        else if (tur == typeof(double) && double.TryParse(normal, stil, CultureInfo.InvariantCulture, out var f))
            ctx.Result = ModelBindingResult.Success(f);
        else
            ctx.ModelState.TryAddModelError(ctx.ModelName, "Geçerli bir sayı girin (ör. 4,5).");
        return Task.CompletedTask;
    }
}

/// <summary>double ve decimal alanlarda <see cref="OndalikSayiBinder"/> kullanılmasını sağlar.</summary>
public class OndalikSayiBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext ctx)
    {
        var tur = Nullable.GetUnderlyingType(ctx.Metadata.ModelType) ?? ctx.Metadata.ModelType;
        return tur == typeof(double) || tur == typeof(decimal) ? new OndalikSayiBinder() : null;
    }
}
