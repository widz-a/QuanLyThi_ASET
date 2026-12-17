namespace QuanLyThi_ASET.Application.Common;

public static class ErrorCodes
{
    public const string Validation = "APP_VALIDATION_ERROR";
    public const string Unauthorized = "APP_UNAUTHORIZED";
    public const string Forbidden = "APP_FORBIDDEN";
    public const string NotFound = "APP_NOT_FOUND";
    public const string Conflict = "APP_CONFLICT";
    public const string Concurrency = "APP_CONCURRENCY_CONFLICT";
    public const string Unexpected = "APP_UNEXPECTED_ERROR";
}

public abstract class AppException : Exception
{
    public string ErrorCode { get; }

    protected AppException(string errorCode, string vietnameseMessage, Exception? innerException = null)
        : base(vietnameseMessage, innerException)
    {
        ErrorCode = errorCode;
    }
}

public sealed class ValidationAppException : AppException
{
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationAppException(IReadOnlyDictionary<string, string[]> errors)
        : base(ErrorCodes.Validation, "Dữ liệu đầu vào không hợp lệ. Vui lòng kiểm tra lại các trường thông tin.")
    {
        Errors = errors;
    }
}

public sealed class UnauthorizedAppException : AppException
{
    public UnauthorizedAppException(string message = "Phiên đăng nhập không hợp lệ hoặc đã hết hạn. Vui lòng đăng nhập lại.")
        : base(ErrorCodes.Unauthorized, message)
    {
    }
}

public sealed class ForbiddenAccessException : AppException
{
    public ForbiddenAccessException(string message = "Bạn không có quyền hoặc không thuộc phạm vi dữ liệu được phép thực hiện thao tác này.")
        : base(ErrorCodes.Forbidden, message)
    {
    }
}

public sealed class NotFoundAppException : AppException
{
    public NotFoundAppException(string message)
        : base(ErrorCodes.NotFound, message)
    {
    }
}

public sealed class ConcurrencyAppException : AppException
{
    public ConcurrencyAppException(
        string message = "Dữ liệu vừa được người dùng khác cập nhật. Vui lòng tải lại trang và thực hiện lại thao tác.",
        Exception? innerException = null)
        : base(ErrorCodes.Concurrency, message, innerException)
    {
    }
}

public sealed record UserFriendlyError(
    string ErrorCode,
    string Message,
    string? CorrelationId,
    IReadOnlyDictionary<string, string[]>? FieldErrors = null);
