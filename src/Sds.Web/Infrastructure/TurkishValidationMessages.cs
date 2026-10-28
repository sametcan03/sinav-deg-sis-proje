using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Sds.Web.Infrastructure;

/// <summary>
/// İş katmanındaki DataAnnotations kuralları mesaj belirtmez; arayüzde Türkçe mesaj gösterilir.
/// Alan adı mesajda geçmez çünkü hata ilgili alanın hemen altında gösterilir.
/// </summary>
internal sealed class TurkishValidationMessages : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (attribute.ErrorMessage is not null || attribute.ErrorMessageResourceName is not null)
                continue;
            attribute.ErrorMessage = attribute switch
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

    public static void Configure(MvcOptions options)
    {
        options.ModelMetadataDetailsProviders.Add(new TurkishValidationMessages());
        var m = options.ModelBindingMessageProvider;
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
