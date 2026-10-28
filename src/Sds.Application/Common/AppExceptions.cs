namespace Sds.Application.Common;

/// <summary>Beklenen iş hataları. API katmanı bunları uygun HTTP koduna çevirir.</summary>
public abstract class AppException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class BadRequestException(string message) : AppException(message, 400);
public class UnauthorizedException(string message = "Oturum bulunamadı.") : AppException(message, 401);
public class ForbiddenException(string message = "Bu işlem için yetkiniz yok.") : AppException(message, 403);
public class NotFoundException(string message = "Kayıt bulunamadı.") : AppException(message, 404);
public class ConflictException(string message) : AppException(message, 409);
public class ServiceUnavailableException(string message) : AppException(message, 503);
