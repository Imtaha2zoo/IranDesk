namespace IranDesk.Core;

/// <summary>اتصال شبکه‌ای Adapter به سرور پیام‌رسان.</summary>
public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Authenticating,
    Authenticated,
    Reconnecting
}

/// <summary>نوع گفت‌وگو.</summary>
public enum ConversationType
{
    Private,
    Group,
    Channel,
    SavedMessages
}

/// <summary>وضعیت ارسال/دریافت یک پیام.</summary>
public enum MessageState
{
    Sending,
    Sent,
    Delivered,
    Seen,
    Failed
}

/// <summary>نوع ضمیمهٔ پیام.</summary>
public enum AttachmentKind
{
    Image,
    Video,
    Audio,
    File,
    Sticker
}

/// <summary>
/// قابلیت‌هایی که یک سرویس پیام‌رسان واقعاً پشتیبانی می‌کند.
/// هیچ قابلیتی نباید بدون پشتیبانی واقعی سرویس فعال اعلام شود.
/// </summary>
[Flags]
public enum AdapterCapabilities
{
    None = 0,
    Text = 1 << 0,
    Image = 1 << 1,
    Video = 1 << 2,
    File = 1 << 3,
    Audio = 1 << 4,
    Contacts = 1 << 5,
    ReadReceipts = 1 << 6,
    Groups = 1 << 7,
    Channels = 1 << 8,
    SearchServerSide = 1 << 9,
    EditMessage = 1 << 10,
    DeleteMessage = 1 << 11,
    MediaDownload = 1 << 12,
    SecondPassword = 1 << 13
}
