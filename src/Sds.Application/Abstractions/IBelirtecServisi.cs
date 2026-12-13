using Sds.Core.Entities;

namespace Sds.Application.Abstractions;

public record BelirtecSonucu(string ErisimBelirteci, DateTime BitisZamani);

public interface IBelirtecServisi
{
    BelirtecSonucu BelirtecOlustur(Kullanici kullanici);
}
