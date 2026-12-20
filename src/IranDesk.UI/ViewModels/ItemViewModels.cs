using IranDesk.Core;
using IranDesk.Core.Models;

namespace IranDesk.UI.ViewModels;

/// <summary>آیتم نمایشی یک گفت‌وگو در فهرست.</summary>
public sealed class ConversationItemViewModel
{
    public required Conversation Conversation { get; init; }
    public string Title => Conversation.Title;
    public string Preview => Conversation.LastMessagePreview ?? "";
    public string TimeText => Conversation.LastActivityAt?.LocalDateTime.ToString("HH:mm") ?? "";
    public int Unread => Conversation.UnreadCount;
    public bool HasUnread => Unread > 0;
}

/// <summary>آیتم نمایشی یک پیام در گفت‌وگو.</summary>
public sealed class MessageItemViewModel
{
    public required Message Message { get; init; }
    public string SenderName => Message.SenderName;
    public string Text => Message.Text ?? (Message.Attachments.Count > 0 ? "📎 رسانه" : "");
    public string TimeText => Message.SentAt.LocalDateTime.ToString("HH:mm");
    public bool IsOutgoing => Message.IsOutgoing;
    public string StateText => Message.State switch
    {
        MessageState.Sending => "در حال ارسال…",
        MessageState.Sent => "ارسال شد",
        MessageState.Delivered => "رسید",
        MessageState.Seen => "خوانده شد",
        MessageState.Failed => "ناموفق",
        _ => ""
    };
}
