using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Sds.Web.Infrastructure;

/// <summary>
/// İş katmanındaki DataAnnotations kuralları mesaj belirtmez; arayüzde Türkçe mesaj gösterilir.
/// Alan adı mesajda geçmez çünkü hata ilgili alanın hemen altında gösterilir.
/// </summary>
internal sealed class TurkceDogrulamaMesajlari : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext baglam)
    {
        foreach (var nitelik in baglam.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (nitelik.ErrorMessage is not null || nitelik.ErrorMessageResourceName is not null)
                continue;
            nitelik.ErrorMessage = nitelik switch
            {
                RequiredAttribute => "Bu alan zorunludur.",
                StringLengthAttribute { MinimumLength: > 0 } => "{2}-{1} karakter arasında olmalı.",
                StringLengthAttribute => "En fazla {1} karakter olabilir.",
                RangeAttribute => "{1} ile {2} arasında olmalı.",
                EmailAddressAttribute => "Geçerli bir e-posta girin.",
                MinLengthAttribute => "En az {1} seçim yapılmalı.",
                MaxLengthAttribute => "En fazla {1} öğe olabilir.",
                CompareAttribute => "Değerler eşleşmiyor.",
                _ => null
            };
        }
    }

    public static void Yapilandir(MvcOptions secenekler)
    {
        secenekler.ModelMetadataDetailsProviders.Add(new TurkceDogrulamaMesajlari());
        var m = secenekler.ModelBindingMessageProvider;
        m.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
        m.SetMissingBindRequiredValueAccessor(_ => "Bu alan zorunludur.");
        m.SetMissingKeyOrValueAccessor(() => "Bu alan zorunludur.");
        m.SetAttemptedValueIsInvalidAccessor((value, _) => $"'{value}' geçerli bir değer değil.");
        m.SetUnknownValueIsInvalidAccessor(_ => "Geçerli bir değer girin.");
        m.SetValueIsInvalidAccessor(value => $"'{value}' geçerli bir değer değil.");
        m.SetValueMustBeANumberAccessor(_ => "Bir sayı girin.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"'{value}' geçerli bir değer değil.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Geçerli bir değer girin.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "Bir sayı girin.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "İstek boş olamaz.");
    }
}
