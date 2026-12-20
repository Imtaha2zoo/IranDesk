namespace IranDesk.Core.Models;

/// <summary>
/// نتیجهٔ شروع ورود با شمارهٔ موبایل؛ مشخص می‌کند سرور چه چیزی از کاربر می‌خواهد.
/// </summary>
public sealed class AuthChallenge
{
    /// <summary>مرحلهٔ بعدی که UI باید نمایش دهد.</summary>
    public required LoginStage NextStage { get; init; }

    /// <summary>هش نشست احراز هویت سمت سرور (phone_code_hash) برای مرحلهٔ کد.</summary>
    public string? PhoneCodeHash { get; init; }

    /// <summary>زمان انقضای کد تأیید در صورت اعلام سرور.</summary>
    public DateTimeOffset? CodeExpiresAt { get; init; }

    /// <summary>شماره‌ای که کد برای آن ارسال شده است.</summary>
    public string? Phone { get; init; }
}

public enum LoginStage
{
    EnterCode,
    EnterSecondPassword,
    Authenticated,
    Failed
}

/// <summary>نتیجهٔ تأیید کد یا رمز دوم.</summary>
public sealed class AuthResult
{
    public required bool Success { get; init; }
    public LoginStage NextStage { get; init; } = LoginStage.Failed;
    public Account? Account { get; init; }
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// داده‌های نشست وارد‌شده. این ساختار هرگز به‌صورت متن ساده ذخیره یا لاگ نمی‌شود؛
/// پیش از ذخیره با DPAPI رمزنگاری می‌شود.
/// </summary>
public sealed record SessionPayload
{
    public required string AdapterId { get; init; }
    public required string AccountId { get; init; }
    public string Phone { get; set; } = "";
    public string DisplayName { get; set; } = "";

    /// <summary>کلید احراز هویت MTProto (auth_key) — بسیار حساس.</summary>
    public byte[]? AuthKey { get; set; }

    public long ServerSalt { get; set; }
    public int DcId { get; set; }
    public string? ServerAddress { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastRefreshUtc { get; set; } = DateTimeOffset.UtcNow;
    public Dictionary<string, string> Extra { get; set; } = [];
}
