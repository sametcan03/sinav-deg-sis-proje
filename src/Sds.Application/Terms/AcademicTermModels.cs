using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Terms;

/// <param name="Season">Fall, Spring, Summer</param>
/// <param name="Status">Open, Closed, Archived</param>
public record AkademikDonemDto(
    Guid Id, string Yil, string Sezon, string Durum, int DersSayisi,
    DateTime OlusturmaZamani, DateTime? KapanisZamani, DateTime? ArsivlenmeZamani);

public class AkademikDonemIstegi
{
    /// <summary>Örn. 2026-2027: art arda iki yıl.</summary>
    [Required, RegularExpression(@"^\d{4}-\d{4}$", ErrorMessage = "Akademik yıl 2026-2027 biçiminde olmalı.")]
    public string Yil { get; init; } = string.Empty;

    /// <summary>Fall, Spring, Summer</summary>
    public Donem Sezon { get; init; }
}
