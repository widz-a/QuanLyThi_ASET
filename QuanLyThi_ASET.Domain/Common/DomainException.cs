namespace QuanLyThi_ASET.Domain.Common;

/// <summary>
/// Exception representing a violated business rule or domain invariant.
/// Messages must be safe and meaningful in Vietnamese for end users.
/// </summary>
public sealed class DomainException : Exception
{
    public string ErrorCode { get; }

    public DomainException(string errorCode, string vietnameseMessage)
        : base(vietnameseMessage)
    {
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? "DOMAIN_RULE_VIOLATION" : errorCode;
    }
}

/// <summary>
/// Domain invariant helper methods.
/// </summary>
public static class Guard
{
    public static string AgainstNullOrWhiteSpace(string? value, string errorCode, string vietnameseMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(errorCode, vietnameseMessage);
        }

        return value.Trim();
    }

    public static string AgainstExceedingLength(string value, int maxLength, string errorCode, string vietnameseMessage)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException(errorCode, vietnameseMessage);
        }

        return value;
    }

    public static void Ensure(bool condition, string errorCode, string vietnameseMessage)
    {
        if (!condition)
        {
            throw new DomainException(errorCode, vietnameseMessage);
        }
    }
}
