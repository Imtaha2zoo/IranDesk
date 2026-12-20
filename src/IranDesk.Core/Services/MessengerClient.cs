using IranDesk.Core.Abstractions;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using Microsoft.Extensions.Logging;

namespace IranDesk.Core.Services;

/// <summary>
/// پوستهٔ یکپارچه روی Adapter فعال: پیام‌های ورودی را در دیتابیس محلی
/// ذخیره می‌کند، وضعیت ارسال را همگام نگه می‌دارد و رویدادها را به UI می‌رساند.
/// </summary>
public sealed class MessengerClient(
    IMessengerAdapter adapter,
    IMessageRepository messageRepository,
    IConversationRepository conversationRepository,
    INotificationService notification,
    ILogger<MessengerClient>? logger = null)
{
    public IMessengerAdapter Adapter => adapter;

    public event EventHandler<Message>? MessageArrived;
    public event EventHandler<Conversation>? ConversationChanged;
    public event EventHandler<ConnectionState>? ConnectionChanged;

    public ConnectionState State => adapter.State;

    public async Task StartAsync(CancellationToken ct = default)
    {
        adapter.StateChanged += OnAdapterStateChanged;
        adapter.MessageReceived += OnMessageReceived;
        adapter.ConversationUpdated += OnConversationUpdated;

        await adapter.InitializeAsync(ct);
        await adapter.StartAsync(ct);
        logger?.LogInformation("MessengerClient برای {Adapter} راه‌اندازی شد.", adapter.DisplayName);
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        adapter.StateChanged -= OnAdapterStateChanged;
        adapter.MessageReceived -= OnMessageReceived;
        adapter.ConversationUpdated -= OnConversationUpdated;
        await adapter.StopAsync(ct);
    }

    // ----- احراز هویت -----
    public Task<AuthChallenge> StartLoginAsync(string phoneE164, CancellationToken ct = default)
        => adapter.StartLoginAsync(phoneE164, ct);

    public Task<AuthResult> VerifyCodeAsync(string code, string? phoneCodeHash, CancellationToken ct = default)
        => adapter.VerifyCodeAsync(code, phoneCodeHash, ct);

    public Task<AuthResult> SubmitSecondPasswordAsync(string password, CancellationToken ct = default)
        => adapter.SubmitSecondPasswordAsync(password, ct);

    public Task<bool> TryRestoreSessionAsync(CancellationToken ct = default)
        => adapter.TryRestoreSessionAsync(ct);

    public Task LogoutAsync(CancellationToken ct = default)
        => adapter.LogoutAsync(ct);

    // ----- گفت‌وگوها و پیام‌ها -----
    public async Task<IReadOnlyList<Conversation>> GetConversationsAsync(CancellationToken ct = default)
    {
        var remote = await adapter.GetConversationsAsync(ct);
        foreach (var conversation in remote)
        {
            await conversationRepository.UpsertAsync(adapter.Id, conversation, ct);
        }
        return remote;
    }

    public Task<IReadOnlyList<Message>> GetMessagesAsync(string conversationId, int pageSize = 50, string? beforeMessageId = null, CancellationToken ct = default)
        => adapter.GetMessagePageAsync(conversationId, pageSize, beforeMessageId, ct);

    public async Task<Message> SendTextAsync(string conversationId, string text, CancellationToken ct = default)
    {
        var message = await adapter.SendTextAsync(conversationId, text, ct);
        await messageRepository.AddAsync(adapter.Id, message, ct);
        return message;
    }

    public async Task<Message> SendFileAsync(string conversationId, Attachment attachment, CancellationToken ct = default)
    {
        var message = await adapter.SendFileAsync(conversationId, attachment, ct);
        await messageRepository.AddAsync(adapter.Id, message, ct);
        return message;
    }

    public Task<Attachment> DownloadAttachmentAsync(Message message, Attachment attachment, string targetPath, CancellationToken ct = default)
        => adapter.DownloadAttachmentAsync(message, attachment, targetPath, ct);

    public Task<IReadOnlyList<Contact>> GetContactsAsync(CancellationToken ct = default)
        => adapter.GetContactsAsync(ct);

    public Task MarkSeenAsync(string conversationId, CancellationToken ct = default)
        => adapter.MarkSeenAsync(conversationId, ct);

    // ----- رویدادها -----
    private void OnAdapterStateChanged(object? sender, ConnectionState state)
        => ConnectionChanged?.Invoke(this, state);

    private void OnMessageReceived(object? sender, MessageReceivedEventArgs e)
    {
        try
        {
            messageRepository.AddAsync(adapter.Id, e.Message).GetAwaiter().GetResult();
            MessageArrived?.Invoke(this, e.Message);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "ذخیره یا انتشار پیام ورودی ناموفق بود.");
        }
    }

    private void OnConversationUpdated(object? sender, ConversationUpdatedEventArgs e)
    {
        try
        {
            conversationRepository.UpsertAsync(adapter.Id, e.Conversation).GetAwaiter().GetResult();
            ConversationChanged?.Invoke(this, e.Conversation);
        }
        catch (AdapterNetworkException)
        {
            // خطای شبکه در آپدیت گفت‌وگو غیربحرانی است
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "به‌روزرسانی گفت‌وگو ناموفق بود.");
        }
    }
}
