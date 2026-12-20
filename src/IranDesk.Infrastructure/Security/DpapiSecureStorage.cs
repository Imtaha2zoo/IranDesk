using System.Security.Cryptography;
using IranDesk.Core.Abstractions;

namespace IranDesk.Infrastructure.Security;

/// <summary>
/// رمزنگاری داده‌های حساس با Windows DPAPI (محدودهٔ کاربر جاری + entropy برنامه).
/// دادهٔ خروجی فقط روی همان حساب ویندوز و همان سیستم قابل بازگشایی است.
/// </summary>
public sealed class DpapiSecureStorage : ISecureStorage
{
    // Entropy برنامه؛ نقش آن جلوگیری از رمزگشایی blob توسط نرم‌افزارهای دیگر همان کاربر است.
    private static readonly byte[] AppEntropy = "IranDesk.Session.Entropy.v1"u8.ToArray();

    public bool IsSupported => OperatingSystem.IsWindows();

    public byte[] Protect(byte[] plainData)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("DPAPI فقط روی ویندوز در دسترس است.");

        return ProtectedData.Protect(plainData, AppEntropy, DataProtectionScope.CurrentUser);
    }

    public byte[] Unprotect(byte[] protectedData)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("DPAPI فقط روی ویندوز در دسترس است.");

        return ProtectedData.Unprotect(protectedData, AppEntropy, DataProtectionScope.CurrentUser);
    }
}
