namespace IranDesk.Core.Exceptions;

/// <summary>خطای پایهٔ ایران‌دسک.</summary>
public class IranDeskException : Exception
{
    public string Code { get; }

    public IranDeskException(string code, string message, Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
    }
}

/// <summary>خطای شبکه یا ترنسپورت Adapter.</summary>
public sealed class AdapterNetworkException(string message, Exception? inner = null)
    : IranDeskException("ADAPTER_NETWORK", message, inner);

/// <summary>خطای احراز هویت (کد اشتباه، منقضی، رمز دوم نامعتبر و …).</summary>
public sealed class AuthException : IranDeskException
{
    public AuthErrorKind Kind { get; }

    public AuthException(AuthErrorKind kind, string message, Exception? inner = null)
        : base($"AUTH_{kind}", message, inner)
    {
        Kind = kind;
    }
}

public enum AuthErrorKind
{
    InvalidPhone,
    InvalidCode,
    CodeExpired,
    FloodWait,
    SecondPasswordRequired,
    InvalidSecondPassword,
    SessionRevoked,
    Unknown
}

/// <summary>
/// یعنی یک قابلیت، به دلیل نبود پشتیبانی رسمی/مستند سرویس یا نبودنِ
/// داده‌های مورد نیاز، هنوز قابل اجرا نیست. این خطا جایگزین رفتار نمایشی/جعلی است.
/// </summary>
public sealed class ProtocolNotReadyException : IranDeskException
{
    public ProtocolNotReadyException(string message)
        : base("PROTOCOL_NOT_READY", message)
    {
    }
}

/// <summary>قابلیتی که سرویس واقعاً از آن پشتیبانی نمی‌کند (بر اساس Capabilities اعلام‌شده).</summary>
public sealed class FeatureNotSupportedException(string message)
    : IranDeskException("FEATURE_NOT_SUPPORTED", message);
