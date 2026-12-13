using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Infrastructure.Auth;

public sealed class JwtBelirtecServisi(IOptions<JwtSecenekleri> secenekler) : IBelirtecServisi
{
    public BelirtecSonucu BelirtecOlustur(Kullanici kullanici)
    {
        var o = secenekler.Value;
        var bitisZamani = DateTime.UtcNow.AddMinutes(o.BitisZamaniDakikasi);

        var talepler = new List<Claim>
        {
            new("sub", kullanici.Id.ToString()),
            new("email", kullanici.Eposta),
            new("name", kullanici.TamAd),
            new("pwd_change", kullanici.SifreDegistirmesiGerekir ? "true" : "false"),
            new("stamp", kullanici.GuvenlikDamgasi)
        };
        talepler.AddRange(kullanici.Roller.AdlaraDonustur().Select(r => new Claim("role", r)));

        var tanimlayici = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(talepler),
            Issuer = o.Yayinci,
            Audience = o.Hedef,
            Expires = bitisZamani,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.ImzalamaAnahtari)),
                SecurityAlgorithms.HmacSha256)
        };

        var belirtec = new JsonWebTokenHandler().CreateToken(tanimlayici);
        return new BelirtecSonucu(belirtec, bitisZamani);
    }
}
