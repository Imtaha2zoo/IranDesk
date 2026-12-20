namespace IranDesk.Core.Abstractions;

using IranDesk.Core.Models;

/// <summary>
/// رمزنگاری داده‌های حساس. روی ویندوز با DPAPI (محدودهٔ کاربر جاری) پیاده‌سازی می‌شود.
/// </summary>
public interface ISecureStorage
{
    /// <summary>آیا این پلتفرم از رمزنگاری امن پشتیبانی می‌کند؟</summary>
    bool IsSupported { get; }

    /// <summary>رمزنگاری دادهٔ حساس؛ خروجی فقط روی همان کاربر/سیستم قابل بازگشایی است.</summary>
    byte[] Protect(byte[] plainData);

    /// <summary>بازگشایی دادهٔ رمزنگاری‌شده.</summary>
    byte[] Unprotect(byte[] protectedData);
}

/// <summary>ذخیرهٔ نشست‌ها (blob رمزنگاری‌شده توسط ISecureStorage).</summary>
public interface ISessionStore
{
    Task SaveAsync(string adapterId, byte[] protectedBlob, CancellationToken ct = default);
    Task<byte[]?> LoadAsync(string adapterId, CancellationToken ct = default);
    Task ClearAsync(string adapterId, CancellationToken ct = default);
}

public interface IConversationRepository
{
    Task UpsertAsync(string adapterId, Conversation conversation, CancellationToken ct = default);
    Task<IReadOnlyList<Conversation>> GetAllAsync(string adapterId, CancellationToken ct = default);
    Task UpdateUnreadAsync(string adapterId, string conversationId, int unreadCount, CancellationToken ct = default);
    Task DeleteAsync(string adapterId, string conversationId, CancellationToken ct = default);
}

public interface IMessageRepository
{
    Task AddAsync(string adapterId, Message message, CancellationToken ct = default);
    Task UpdateStateAsync(string adapterId, string messageId, MessageState state, CancellationToken ct = default);
    Task<IReadOnlyList<Message>> GetPageAsync(string adapterId, string conversationId, int pageSize, string? beforeMessageId, CancellationToken ct = default);
    Task<Message?> GetByIdAsync(string adapterId, string messageId, CancellationToken ct = default);
}

public interface IContactRepository
{
    Task UpsertRangeAsync(string adapterId, IReadOnlyList<Contact> contacts, CancellationToken ct = default);
    Task<IReadOnlyList<Contact>> GetAllAsync(string adapterId, CancellationToken ct = default);
    Task<IReadOnlyList<Contact>> SearchAsync(string adapterId, string query, CancellationToken ct = default);
}

/// <summary>اعلان پیام جدید برای UI.</summary>
public interface INotificationService
{
    void ShowMessageNotification(string conversationTitle, string senderName, string body, string? conversationId);
    void ShowInfo(string title, string body);
    void ShowError(string title, string body);
}
