namespace IranDesk.Core.Models;

/// <summary>حساب کاربری وارد‌شده.</summary>
public sealed class Account
{
    public required string Id { get; init; }
    public string DisplayName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Username { get; set; }
    public string? AvatarLocalPath { get; set; }
}

/// <summary>یک گفت‌وگو (چت خصوصی، گروه یا کانال).</summary>
public sealed class Conversation
{
    public required string Id { get; init; }
    public required ConversationType Type { get; init; }
    public string Title { get; set; } = "";
    public string? LastMessagePreview { get; set; }
    public DateTimeOffset? LastActivityAt { get; set; }
    public int UnreadCount { get; set; }
    public int? MemberCount { get; set; }
    public string? AvatarLocalPath { get; set; }
    public bool IsPinned { get; set; }
}

/// <summary>پیام متنی یا رسانه‌ای.</summary>
public sealed class Message
{
    public required string Id { get; init; }
    public required string ConversationId { get; init; }
    public string SenderId { get; set; } = "";
    public string SenderName { get; set; } = "";
    public string? Text { get; set; }
    public List<Attachment> Attachments { get; init; } = [];
    public DateTimeOffset SentAt { get; set; }
    public MessageState State { get; set; } = MessageState.Sent;
    public bool IsOutgoing { get; set; }
}

/// <summary>فایل یا رسانهٔ ضمیمهٔ پیام.</summary>
public sealed class Attachment
{
    public required AttachmentKind Kind { get; init; }
    public string FileName { get; set; } = "";
    public long SizeBytes { get; set; }
    public string? MimeType { get; set; }
    public string? LocalPath { get; set; }
    public string? RemoteUrl { get; set; }
    public long RemoteFileId { get; set; }
}

/// <summary>مخاطب.</summary>
public sealed class Contact
{
    public required string Id { get; init; }
    public string DisplayName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Username { get; set; }
    public string? AvatarLocalPath { get; set; }
}
