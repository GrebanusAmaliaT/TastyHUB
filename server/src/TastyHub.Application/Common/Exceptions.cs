namespace TastyHub.Application.Common;

/// <summary>Eroare de business cu mesaj în limba română, mapată de API la un răspuns ProblemDetails.</summary>
public class AppException(string message, int statusCode = 400, IDictionary<string, string[]>? errors = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public IDictionary<string, string[]>? Errors { get; } = errors;
}

public class NotFoundException(string message = "Resursa nu a fost găsită.") : AppException(message, 404);
public class ForbiddenException(string message = "Nu ai dreptul să faci această acțiune.") : AppException(message, 403);
public class ConflictException(string message) : AppException(message, 409);
public class UnauthorizedAppException(string message = "Trebuie să fii autentificat.") : AppException(message, 401);

public class ValidationAppException(IDictionary<string, string[]> errors, string message = "Datele introduse nu sunt valide.")
    : AppException(message, 400, errors)
{
    public static ValidationAppException For(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] }, message);
}
