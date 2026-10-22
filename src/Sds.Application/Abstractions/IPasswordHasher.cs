namespace Sds.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);

    /// <summary>Kullanıcı yokken de aynı sürede doğrulama yapmak için (zamanlama saldırısını azaltır).</summary>
    string DummyHash { get; }
}
