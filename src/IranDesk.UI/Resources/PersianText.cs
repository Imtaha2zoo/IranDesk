namespace IranDesk.UI.Resources;

/// <summary>
/// همهٔ متن‌های رابط کاربری به زبان فارسی، متمرکز و کامپایل‌زمان (بدون رشتهٔ جادویی).
/// </summary>
public static class PersianText
{
    public const string AppName = "ایران‌دسک";
    public const string SoroushAdapterName = "سروش پلاس";

    // پنجرهٔ ورود
    public const string LoginTitle = "ورود به سروش پلاس";
    public const string LoginSubtitle = "با شمارهٔ موبایل حساب شخصی خود وارد شوید";
    public const string PhoneLabel = "شمارهٔ موبایل";
    public const string PhonePlaceholder = "۰۹۱۲۳۴۵۶۷۸۹";
    public const string SendCodeButton = "دریافت کد تأیید";
    public const string CodeLabel = "کد تأیید";
    public const string CodeSentTo = "کد تأیید به شماره {0} ارسال شد";
    public const string VerifyButton = "تأیید و ورود";
    public const string ResendCode = "ارسال مجدد کد";
    public const string SecondPasswordLabel = "رمز دوم";
    public const string SecondPasswordHint = "حساب شما رمز دوم دارد؛ رمز را وارد کنید";
    public const string ConfirmPasswordButton = "تأیید رمز دوم";
    public const string BackButton = "بازگشت";
    public const string SecureSessionNote = "نشست شما با Windows DPAPI رمزنگاری و فقط روی همین سیستم ذخیره می‌شود.";
    public const string Connecting = "در حال اتصال به سرور سروش پلاس…";
    public const string Verifying = "در حال بررسی…";
    public const string SendingCode = "در حال ارسال کد…";

    // پوستهٔ اصلی
    public const string ConversationsTitle = "گفت‌وگوها";
    public const string SearchPlaceholder = "جست‌وجوی گفت‌وگو…";
    public const string EmptyConversations = "فهرست گفت‌وگوها در فاز بعدی فعال می‌شود";
    public const string EmptyConversationsNote =
        "ورود واقعی حساب شخصی شما کامل شد و نشست با DPAPI ذخیره شد. " +
        "دریافت گفت‌وگوها به متدهای messages.* پروتکل نیاز دارد که طبق نقشهٔ راه " +
        "(docs/05-adapter-roadmap.md) روی همین زیرساخت اضافه می‌شود — بدون هیچ دادهٔ نمایشی.";
    public const string MessagePlaceholder = "پیام خود را بنویسید…";
    public const string SendButton = "ارسال";
    public const string AttachButton = "پیوست فایل";
    public const string ConnectedState = "متصل";
    public const string ConnectingState = "در حال اتصال…";
    public const string DisconnectedState = "قطع";
    public const string ReconnectingState = "اتصال مجدد…";
    public const string AuthenticatingState = "در حال احراز هویت…";
    public const string Logout = "خروج از حساب";
    public const string LogoutConfirm = "از حساب سروش پلاس خارج می‌شوید؟ نشست ذخیره‌شده پاک خواهد شد.";
    public const string LogoutTitle = "خروج امن";
    public const string AboutApp = "دربارهٔ ایران‌دسک";

    // اعلان‌ها و خطاها
    public const string ErrorTitle = "خطا";
    public const string NoticeTitle = "پیام";
    public const string NewMessageNotification = "پیام جدید";
    public const string NetworkError = "اتصال به سرور ممکن نشد؛ اینترنت را بررسی و دوباره تلاش کنید.";
    public const string ProtocolNotReady =
        "این قابلیت در این نسخه فعال نیست: لایهٔ پروتکل مربوطه در فاز بعدی نقشه راه پیاده‌سازی می‌شود. جزئیات در مستندات پروژه.";
    public const string GenericError = "یک خطای غیرمنتظره رخ داد. جزئیات در گزارش‌های برنامه ثبت شد.";
    public const string EnterPhoneFirst = "ابتدا شمارهٔ موبایل را وارد کنید.";
    public const string InvalidPhoneFormat = "شمارهٔ موبایل معتبر نیست (مثال: ۰۹۱۲۳۴۵۶۷۸۹).";
    public const string EnterCodeFirst = "کد تأیید را وارد کنید.";
    public const string EnterPasswordFirst = "رمز دوم را وارد کنید.";
    public const string LoginSuccess = "ورود موفق — خوش آمدید {0}!";
    public const string SessionRestored = "نشست قبلی بازیابی شد.";

    // وضعیت دسترس‌پذیری سرور (نوار پایین پنجرهٔ ورود)
    public const string ServerProbeChecking = "در حال بررسی اتصال شبکه به سرور سروش پلاس…";
    public const string ServerProbeOk = "اتصال شبکه به سرور سروش پلاس: برقرار است";
    public const string ServerProbeTimeout = "اتصال شبکه به سرور سروش پلاس: بدون پاسخ (مهلت تمام شد)";
    public const string ServerProbeFail = "اتصال شبکه به سرور سروش پلاس: ناموفق — اینترنت/دسترسی شبکه را بررسی کنید";
}
