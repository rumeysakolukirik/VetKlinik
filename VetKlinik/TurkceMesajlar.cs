using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VetKlinik;

/// <summary>
/// ASP.NET'in hazır İngilizce doğrulama mesajlarını Türkçeye çevirir.
/// Hem formlarda (sunucu + istemci tarafı) hem REST API cevaplarında Türkçe mesaj görünür.
/// </summary>
public static class TurkceMesajlar
{
    public static void Uygula(MvcOptions o)
    {
        // Model bağlama mesajları (ör. saat alanına "25:00", sayı alanına "abc" yazılması)
        var m = o.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
        m.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Girilen değer geçerli değil.");
        m.SetValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
        m.SetValueMustBeANumberAccessor(alan => $"{alan} bir sayı olmalıdır.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan bir sayı olmalıdır.");
        m.SetValueMustNotBeNullAccessor(deger => $"'{deger}' değeri boş olamaz.");
        m.SetMissingBindRequiredValueAccessor(alan => $"{alan} alanı zorunludur.");
        m.SetMissingKeyOrValueAccessor(() => "Değer zorunludur.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");

        // Kendi mesajı yazılmamış [Required], [StringLength], [Range]... kuralları için Türkçe mesaj
        o.ModelMetadataDetailsProviders.Add(new DogrulamaMesajSaglayici());
    }

    /// <summary>
    /// JSON çözümleyicinin İngilizce hatalarını (bozuk JSON, yanlış alan türü) Türkçeye çevirir.
    /// Bu hatalarda alan adı "$" veya "$.alanAdi" biçimindedir.
    /// </summary>
    public static string ApiHatasi(string alan, string mesaj)
    {
        if (!alan.StartsWith('$')) return mesaj;
        var ad = alan.TrimStart('$', '.');
        return string.IsNullOrEmpty(ad)
            ? "İstek gövdesi geçerli bir JSON değil."
            : $"{ad} alanının değeri geçersiz veya türü yanlış.";
    }

    private sealed class DogrulamaMesajSaglayici : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var a in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            {
                // Kendi Türkçe mesajı yazılmış kurallara dokunulmaz. (E-posta/telefon kuralları
                // İngilizce varsayılan mesajı önceden doldurduğu için "The ..." ile başlayanlar da çevrilir.)
                var varsayilan = string.IsNullOrEmpty(a.ErrorMessage) || a.ErrorMessage.StartsWith("The ", StringComparison.Ordinal);
                if (!varsayilan || a.ErrorMessageResourceType is not null) continue;
                a.ErrorMessage = a switch
                {
                    RequiredAttribute => "{0} alanı zorunludur.",
                    StringLengthAttribute { MinimumLength: > 0 } => "{0} en az {2}, en fazla {1} karakter olmalıdır.",
                    StringLengthAttribute => "{0} en fazla {1} karakter olabilir.",
                    RangeAttribute => "{0} {1} ile {2} arasında olmalıdır.",
                    EmailAddressAttribute => "{0} geçerli bir e-posta adresi olmalıdır.",
                    PhoneAttribute => "{0} geçerli bir telefon numarası olmalıdır.",
                    CompareAttribute => "{0} ile {1} eşleşmiyor.",
                    _ => a.ErrorMessage
                };
            }
        }
    }
}
