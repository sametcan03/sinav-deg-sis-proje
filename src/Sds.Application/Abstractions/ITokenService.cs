using Sds.Core.Entities;

namespace Sds.Application.Abstractions;

public record TokenResult(string AccessToken, DateTime ExpiresAt);

public interface ITokenService
{
    TokenResult CreateToken(User user);
}
