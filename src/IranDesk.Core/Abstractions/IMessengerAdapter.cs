using IranDesk.Core.Models;

namespace IranDesk.Core.Abstractions;

/// <summary>
/// قرارداد یکتا برای اتصال ایران‌دسک به هر پیام‌رسان.
/// هر پیام‌رسان یک Adapter مستقل دارد؛ هستهٔ ایران‌دسک فقط با این قرارداد کار می‌کند.
/// پیاده‌سازی‌ها باید Thread-safe و Async باشند و هیچ‌وقت token، کد یا رمز را لاگ نکنند.
/// </summary>
public interface IMessengerAdapter : IAsyncDisposable
{
    /// <summary>شناسهٔ یکتا (مثلاً "soroush-plus").</summary>
    string Id { get; }

    /// <summary>نام نمایشی فارسی (مثلاً "سروش پلاس").</summary>
    string DisplayName { get; }

    /// <summary>قابلیت‌هایی که سرویس واقعاً پشتیبانی می‌کند.</summary>
    AdapterCapabilities Capabilities { get; }

    ConnectionState State { get; }

    event EventHandler<ConnectionState>? StateChanged;

    /// <summary>پیام دریافتی از سرور (پس از ورود موفق).</summary>
    event EventHandler<MessageReceivedEventArgs>? MessageReceived;

    /// <summary>به‌روزرسانی یک گفت‌وگو (پیام جدید، خوانده‌شدن و …).</summary>
    event EventHandler<ConversationUpdatedEventArgs>? ConversationUpdated;

    // ----- چرخهٔ حیات -----
    Task InitializeAsync(CancellationToken ct = default);
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);

    // ----- احراز هویت حساب شخصی -----
    /// <summary>ارسال کد تأیید به شمارهٔ موبایل.</summary>
    Task<AuthChallenge> StartLoginAsync(string phoneE164, CancellationToken ct = default);

    /// <summary>تأیید کد دریافتی؛ ممکن است به مرحلهٔ رمز دوم برود.</summary>
    Task<AuthResult> VerifyCodeAsync(string code, string? phoneCodeHash, CancellationToken ct = default);

    /// <summary>ارسال رمز دوم در صورت درخواست سرور.</summary>
    Task<AuthResult> SubmitSecondPasswordAsync(string password, CancellationToken ct = default);

    /// <summary>بازگشایی نشست ذخیره‌شده و ورود بی‌صدا؛ false یعنی نشست معتبر نبود.</summary>
    Task<bool> TryRestoreSessionAsync(CancellationToken ct = default);

    /// <summary>خروج امن و لغو نشست.</summary>
    Task LogoutAsync(CancellationToken ct = default);

    // ----- پیام‌رسانی -----
    Task<IReadOnlyList<Conversation>> GetConversationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Message>> GetMessagePageAsync(string conversationId, int pageSize, string? beforeMessageId, CancellationToken ct = default);
    Task<Message> SendTextAsync(string conversationId, string text, CancellationToken ct = default);
    Task<Message> SendFileAsync(string conversationId, Attachment attachment, CancellationToken ct = default);
    Task<Attachment> DownloadAttachmentAsync(Message message, Attachment attachment, string targetPath, CancellationToken ct = default);
    Task<IReadOnlyList<Contact>> GetContactsAsync(CancellationToken ct = default);
    Task MarkSeenAsync(string conversationId, CancellationToken ct = default);
}

public sealed class MessageReceivedEventArgs(Message message) : EventArgs
{
    public Message Message { get; } = message;
}

public sealed class ConversationUpdatedEventArgs(Conversation conversation, Message? causedByMessage) : EventArgs
{
    public Conversation Conversation { get; } = conversation;
    public Message? CausedByMessage { get; } = causedByMessage;
}
