using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Outcomes;

public record OgrenmeCiktiDto(Guid Id, int Numara, string Kod, string Aciklama, string Kaynak, int BagliSoruSayisi);

public class OgrenmeCiktiIstegi
{
    /// <summary>Boş bırakılırsa sıradaki numara verilir.</summary>
    [Range(1, 999)]
    public int? Numara { get; init; }

    [Required, StringLength(1000, MinimumLength = 3)]
    public string Aciklama { get; init; } = string.Empty;

    /// <summary>Manual ya da Bologna.</summary>
    public CiktiKaynagi Kaynak { get; init; } = CiktiKaynagi.Elle;
}

public class CiktiIceAktarmaIstegi
{
    /// <summary>
    /// Her satıra bir kazanım. "1. ...", "ÖÇ1: ...", "K2) ..." gibi numaralı satırlar tanınır;
    /// numaralı listede numarasız satırlar önceki kazanımın devamı sayılır.
    /// </summary>
    [Required, StringLength(100_000, MinimumLength = 3)]
    public string Metin { get; init; } = string.Empty;

    /// <summary>true: dersin mevcut kazanımları silinip yerine konur. false: aynı numaralı olanlar güncellenir, diğerleri eklenir.</summary>
    public bool Degistirme { get; init; }

    public CiktiKaynagi Kaynak { get; init; } = CiktiKaynagi.Elle;
}

public record CiktiIceAktarmaSonucDto(int Olusturulan, int Guncellenen, int Silinen, List<OgrenmeCiktiDto> Ciktilar);
