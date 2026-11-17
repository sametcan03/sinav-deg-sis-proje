using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Terms;

/// <param name="Season">Fall, Spring, Summer</param>
/// <param name="Status">Open, Closed, Archived</param>
public record AcademicTermDto(
    Guid Id, string Year, string Season, string Status, int CourseCount,
    DateTime CreatedAt, DateTime? ClosedAt, DateTime? ArchivedAt);

public class AcademicTermRequest
{
    /// <summary>Örn. 2026-2027: art arda iki yıl.</summary>
    [Required, RegularExpression(@"^\d{4}-\d{4}$", ErrorMessage = "Akademik yıl 2026-2027 biçiminde olmalı.")]
    public string Year { get; init; } = string.Empty;

    /// <summary>Fall, Spring, Summer</summary>
    public Term Season { get; init; }
}
