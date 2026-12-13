using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Organization;

/// <param name="BenimMi">Kullanıcının (Dekanlık) kendi fakültesi; yalnız bunun adı düzenlenebilir.</param>
public record FakulteDto(Guid Id, string Ad, bool BenimMi = false);

public class FakulteIstegi
{
    [Required, StringLength(200)]
    public string Ad { get; init; } = string.Empty;
}

public record BolumDto(Guid Id, Guid FakulteId, string FakulteAdi, string Ad);

public class BolumIstegi
{
    [Required]
    public Guid FakulteId { get; init; }

    [Required, StringLength(200)]
    public string Ad { get; init; } = string.Empty;
}
