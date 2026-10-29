namespace Sds.Application.Common;

/// <summary>Beklenen iş hataları. API katmanı bunları uygun HTTP koduna çevirir.</summary>
public abstract class AppException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <param name="field">Hatalı form alanının adı (ör. "QuestionCount"); arayüz bu alanı temizleyip işaretler.</param>
public class BadRequestException(string message, string? field = null) : AppException(message, 400)
{
    public string? Field { get; } = field;
}
public class UnauthorizedException(string message = "Oturum bulunamadı.") : AppException(message, 401);
public class ForbiddenException(string message = "Bu işlem için yetkiniz yok.") : AppException(message, 403);
public class NotFoundException(string message = "Kayıt bulunamadı.") : AppException(message, 404);
public class ConflictException(string message) : AppException(message, 409);
public class ServiceUnavailableException(string message) : AppException(message, 503);
