using System.Text.Json;
using IranDesk.Core;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Models;
using Microsoft.Data.Sqlite;

namespace IranDesk.Infrastructure.Database;

public sealed class SqliteConversationRepository(IranDeskDatabase db) : IConversationRepository
{
    public Task UpsertAsync(string adapterId, Conversation conversation, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO conversations (adapter_id, id, type, title, last_message_preview, last_activity_at_utc,
                                       unread_count, member_count, avatar_path, is_pinned)
            VALUES ($a, $id, $type, $title, $preview, $last, $unread, $members, $avatar, $pinned)
            ON CONFLICT(adapter_id, id) DO UPDATE SET
                type = excluded.type,
                title = excluded.title,
                last_message_preview = excluded.last_message_preview,
                last_activity_at_utc = excluded.last_activity_at_utc,
                unread_count = excluded.unread_count,
                member_count = excluded.member_count,
                avatar_path = excluded.avatar_path,
                is_pinned = excluded.is_pinned;
            """;
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", conversation.Id);
        cmd.Parameters.AddWithValue("$type", (int)conversation.Type);
        cmd.Parameters.AddWithValue("$title", conversation.Title);
        cmd.Parameters.AddWithValue("$preview", (object?)conversation.LastMessagePreview ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$last", conversation.LastActivityAt?.ToUnixTimeMilliseconds() ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$unread", conversation.UnreadCount);
        cmd.Parameters.AddWithValue("$members", conversation.MemberCount ?? (object)DBNull.Value);
        cmd.Parameters.AddWithValue("$avatar", (object?)conversation.AvatarLocalPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$pinned", conversation.IsPinned ? 1 : 0);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Conversation>> GetAllAsync(string adapterId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, type, title, last_message_preview, last_activity_at_utc, unread_count, member_count, avatar_path, is_pinned
            FROM conversations WHERE adapter_id = $a
            ORDER BY is_pinned DESC, last_activity_at_utc DESC;
            """;
        cmd.Parameters.AddWithValue("$a", adapterId);

        var list = new List<Conversation>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Conversation
            {
                Id = reader.GetString(0),
                Type = (ConversationType)reader.GetInt32(1),
                Title = reader.GetString(2),
                LastMessagePreview = reader.IsDBNull(3) ? null : reader.GetString(3),
                LastActivityAt = reader.IsDBNull(4) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(4)),
                UnreadCount = reader.GetInt32(5),
                MemberCount = reader.IsDBNull(6) ? null : reader.GetInt32(6),
                AvatarLocalPath = reader.IsDBNull(7) ? null : reader.GetString(7),
                IsPinned = reader.GetInt32(8) == 1
            });
        }
        return Task.FromResult<IReadOnlyList<Conversation>>(list);
    }

    public Task UpdateUnreadAsync(string adapterId, string conversationId, int unreadCount, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE conversations SET unread_count = $u WHERE adapter_id = $a AND id = $id;";
        cmd.Parameters.AddWithValue("$u", unreadCount);
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", conversationId);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string adapterId, string conversationId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM conversations WHERE adapter_id = $a AND id = $id;";
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", conversationId);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}

public sealed class SqliteMessageRepository(IranDeskDatabase db) : IMessageRepository
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public Task AddAsync(string adapterId, Message message, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO messages (adapter_id, id, conversation_id, sender_id, sender_name, text, sent_at_utc, state, is_outgoing, attachments_json)
            VALUES ($a, $id, $conv, $senderId, $senderName, $text, $sentAt, $state, $outgoing, $attachments)
            ON CONFLICT(adapter_id, id) DO UPDATE SET
                text = excluded.text,
                state = excluded.state,
                attachments_json = excluded.attachments_json;
            """;
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", message.Id);
        cmd.Parameters.AddWithValue("$conv", message.ConversationId);
        cmd.Parameters.AddWithValue("$senderId", message.SenderId);
        cmd.Parameters.AddWithValue("$senderName", message.SenderName);
        cmd.Parameters.AddWithValue("$text", (object?)message.Text ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$sentAt", message.SentAt.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$state", (int)message.State);
        cmd.Parameters.AddWithValue("$outgoing", message.IsOutgoing ? 1 : 0);
        cmd.Parameters.AddWithValue("$attachments",
            message.Attachments.Count > 0
                ? JsonSerializer.Serialize(message.Attachments, JsonOpts)
                : (object)DBNull.Value);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task UpdateStateAsync(string adapterId, string messageId, MessageState state, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE messages SET state = $s WHERE adapter_id = $a AND id = $id;";
        cmd.Parameters.AddWithValue("$s", (int)state);
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", messageId);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Message>> GetPageAsync(string adapterId, string conversationId, int pageSize, string? beforeMessageId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        var sql = """
            SELECT id, conversation_id, sender_id, sender_name, text, sent_at_utc, state, is_outgoing, attachments_json
            FROM messages
            WHERE adapter_id = $a AND conversation_id = $conv
            """;
        if (!string.IsNullOrEmpty(beforeMessageId))
        {
            sql += """
              AND sent_at_utc < (SELECT sent_at_utc FROM messages WHERE adapter_id = $a AND id = $before)
              """;
            cmd.Parameters.AddWithValue("$before", beforeMessageId);
        }
        sql += " ORDER BY sent_at_utc DESC LIMIT $limit;";
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$conv", conversationId);
        cmd.Parameters.AddWithValue("$limit", pageSize);

        var list = new List<Message>();
        using (var reader = cmd.ExecuteReader())
        {
            while (reader.Read())
            {
                list.Add(new Message
                {
                    Id = reader.GetString(0),
                    ConversationId = reader.GetString(1),
                    SenderId = reader.GetString(2),
                    SenderName = reader.GetString(3),
                    Text = reader.IsDBNull(4) ? null : reader.GetString(4),
                    SentAt = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)),
                    State = (MessageState)reader.GetInt32(6),
                    IsOutgoing = reader.GetInt32(7) == 1,
                    Attachments = reader.IsDBNull(8)
                        ? []
                        : JsonSerializer.Deserialize<List<Attachment>>(reader.GetString(8), JsonOpts) ?? []
                });
            }
        }
        list.Reverse(); // قدیمی‌ترین در ابتدا برای نمایش چت
        return Task.FromResult<IReadOnlyList<Message>>(list);
    }

    public Task<Message?> GetByIdAsync(string adapterId, string messageId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, conversation_id, sender_id, sender_name, text, sent_at_utc, state, is_outgoing, attachments_json
            FROM messages WHERE adapter_id = $a AND id = $id;
            """;
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$id", messageId);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return Task.FromResult<Message?>(null);
        var message = new Message
        {
            Id = reader.GetString(0),
            ConversationId = reader.GetString(1),
            SenderId = reader.GetString(2),
            SenderName = reader.GetString(3),
            Text = reader.IsDBNull(4) ? null : reader.GetString(4),
            SentAt = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)),
            State = (MessageState)reader.GetInt32(6),
            IsOutgoing = reader.GetInt32(7) == 1,
            Attachments = reader.IsDBNull(8)
                ? []
                : JsonSerializer.Deserialize<List<Attachment>>(reader.GetString(8), JsonOpts) ?? []
        };
        return Task.FromResult<Message?>(message);
    }
}

public sealed class SqliteContactRepository(IranDeskDatabase db) : IContactRepository
{
    public Task UpsertRangeAsync(string adapterId, IReadOnlyList<Contact> contacts, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO contacts (adapter_id, id, display_name, phone, username, avatar_path)
            VALUES ($a, $id, $name, $phone, $username, $avatar)
            ON CONFLICT(adapter_id, id) DO UPDATE SET
                display_name = excluded.display_name,
                phone = excluded.phone,
                username = excluded.username,
                avatar_path = excluded.avatar_path;
            """;
        var pA = cmd.Parameters.Add("$a", SqliteType.Text);
        var pId = cmd.Parameters.Add("$id", SqliteType.Text);
        var pName = cmd.Parameters.Add("$name", SqliteType.Text);
        var pPhone = cmd.Parameters.Add("$phone", SqliteType.Text);
        var pUser = cmd.Parameters.Add("$username", SqliteType.Text);
        var pAvatar = cmd.Parameters.Add("$avatar", SqliteType.Text);

        foreach (var contact in contacts)
        {
            pA.Value = adapterId;
            pId.Value = contact.Id;
            pName.Value = contact.DisplayName;
            pPhone.Value = contact.Phone;
            pUser.Value = (object?)contact.Username ?? DBNull.Value;
            pAvatar.Value = (object?)contact.AvatarLocalPath ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Contact>> GetAllAsync(string adapterId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, display_name, phone, username, avatar_path FROM contacts WHERE adapter_id = $a ORDER BY display_name COLLATE NOCASE;";
        cmd.Parameters.AddWithValue("$a", adapterId);
        var list = new List<Contact>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Contact
            {
                Id = reader.GetString(0),
                DisplayName = reader.GetString(1),
                Phone = reader.GetString(2),
                Username = reader.IsDBNull(3) ? null : reader.GetString(3),
                AvatarLocalPath = reader.IsDBNull(4) ? null : reader.GetString(4)
            });
        }
        return Task.FromResult<IReadOnlyList<Contact>>(list);
    }

    public Task<IReadOnlyList<Contact>> SearchAsync(string adapterId, string query, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, display_name, phone, username, avatar_path FROM contacts
            WHERE adapter_id = $a AND (display_name LIKE $q OR phone LIKE $q OR username LIKE $q)
            ORDER BY display_name COLLATE NOCASE LIMIT 100;
            """;
        cmd.Parameters.AddWithValue("$a", adapterId);
        cmd.Parameters.AddWithValue("$q", $"%{query}%");
        var list = new List<Contact>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Contact
            {
                Id = reader.GetString(0),
                DisplayName = reader.GetString(1),
                Phone = reader.GetString(2),
                Username = reader.IsDBNull(3) ? null : reader.GetString(3),
                AvatarLocalPath = reader.IsDBNull(4) ? null : reader.GetString(4)
            });
        }
        return Task.FromResult<IReadOnlyList<Contact>>(list);
    }
}
