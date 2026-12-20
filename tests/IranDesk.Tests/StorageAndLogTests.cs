using IranDesk.Core;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Models;
using IranDesk.Adapters.Soroush;
using IranDesk.Core.Services;
using IranDesk.Core;
using IranDesk.Infrastructure;
using IranDesk.Infrastructure.Database;
using IranDesk.Infrastructure.Logging;
using Xunit;

namespace IranDesk.Tests;

/// <summary>ذخیرهٔ امن ساختگی برای تست (XOR — فقط برای تست منطق، نه امنیت واقعی).</summary>
public sealed class FakeSecureStorage : ISecureStorage
{
    public bool IsSupported => true;
    private const byte Mask = 0x5A;

    public byte[] Protect(byte[] plainData) => plainData.Select(b => (byte)(b ^ Mask)).ToArray();
    public byte[] Unprotect(byte[] protectedData) => protectedData.Select(b => (byte)(b ^ Mask)).ToArray();
}

public sealed class InMemorySessionStore : ISessionStore
{
    public Dictionary<string, byte[]> Blobs { get; } = [];
    public Task SaveAsync(string adapterId, byte[] protectedBlob, CancellationToken ct = default)
    {
        Blobs[adapterId] = protectedBlob;
        return Task.CompletedTask;
    }
    public Task<byte[]?> LoadAsync(string adapterId, CancellationToken ct = default)
        => Task.FromResult(Blobs.TryGetValue(adapterId, out var blob) ? blob : null);
    public Task ClearAsync(string adapterId, CancellationToken ct = default)
    {
        Blobs.Remove(adapterId);
        return Task.CompletedTask;
    }
}

public class SessionManagerTests
{
    private static SessionPayload SampleSession() => new()
    {
        AdapterId = SoroushPlusAdapter.AdapterId,
        AccountId = "1000",
        Phone = "+989121234567",
        DisplayName = "کاربر تست",
        AuthKey = Enumerable.Range(0, 256).Select(i => (byte)(i % 251)).ToArray(),
        ServerSalt = 0x1F2E3D4C5B6A7988,
        DcId = 3
    };

    [Fact]
    public async Task Save_And_Load_Preserves_Session()
    {
        var manager = new SessionManager(new InMemorySessionStore(), new FakeSecureStorage());
        await manager.SaveAsync(SampleSession());
        var loaded = await manager.LoadAsync(SoroushPlusAdapter.AdapterId);
        Assert.NotNull(loaded);
        Assert.Equal("+989121234567", loaded!.Phone);
        Assert.Equal(0x1F2E3D4C5B6A7988, loaded.ServerSalt);
        Assert.Equal(SampleSession().AuthKey, loaded.AuthKey);
    }

    [Fact]
    public async Task Stored_Blob_Is_Not_Plaintext_Json()
    {
        var store = new InMemorySessionStore();
        var manager = new SessionManager(store, new FakeSecureStorage());
        await manager.SaveAsync(SampleSession());
        var blob = store.Blobs[SoroushPlusAdapter.AdapterId];
        var asText = System.Text.Encoding.UTF8.GetString(blob);
        Assert.DoesNotContain("authKey", asText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("+989121234567", asText);
    }

    [Fact]
    public async Task Corrupted_Blob_Returns_Null_And_Clears()
    {
        var store = new InMemorySessionStore();
        store.Blobs[SoroushPlusAdapter.AdapterId] = [0x01, 0x02, 0x03]; // blob غیرمجاز
        var manager = new SessionManager(store, new FakeSecureStorage());
        var loaded = await manager.LoadAsync(SoroushPlusAdapter.AdapterId);
        Assert.Null(loaded);
        Assert.Empty(store.Blobs); // پاک شده باشد
    }

    [Fact]
    public async Task Clear_Removes_Session()
    {
        var store = new InMemorySessionStore();
        var manager = new SessionManager(store, new FakeSecureStorage());
        await manager.SaveAsync(SampleSession());
        await manager.ClearAsync(SoroushPlusAdapter.AdapterId);
        Assert.Null(await manager.LoadAsync(SoroushPlusAdapter.AdapterId));
    }
}

public class RepositoryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"irandesk-test-{Guid.NewGuid():N}.db");
    private IranDeskDatabase _db = null!;

    private IranDeskDatabase Db()
    {
        _db ??= new IranDeskDatabase(_dbPath);
        _db.Initialize();
        return _db;
    }

    public void Dispose()
    {
        _db?.Dispose();
        try { File.Delete(_dbPath); } catch { }
    }

    [Fact]
    public async Task Conversation_Upsert_And_GetAll()
    {
        var repo = new SqliteConversationRepository(Db());
        await repo.UpsertAsync("soroush-plus", new Conversation
        {
            Id = "c1", Type = ConversationType.Private, Title = "علی",
            LastMessagePreview = "سلام", LastActivityAt = DateTimeOffset.UtcNow, UnreadCount = 2
        });
        var all = await repo.GetAllAsync("soroush-plus");
        Assert.Single(all);
        Assert.Equal("علی", all[0].Title);
        Assert.Equal(2, all[0].UnreadCount);
    }

    [Fact]
    public async Task Message_Add_GetPage_UpdateState()
    {
        var repo = new SqliteMessageRepository(Db());
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            await repo.AddAsync("soroush-plus", new Message
            {
                Id = $"m{i}", ConversationId = "c1", SenderId = "u1", SenderName = "علی",
                Text = $"پیام {i}", SentAt = now.AddSeconds(i), IsOutgoing = i % 2 == 0
            });
        }
        var page = await repo.GetPageAsync("soroush-plus", "c1", 10, null);
        Assert.Equal(5, page.Count);
        Assert.Equal("پیام 0", page[0].Text); // قدیمی‌ترین اول
        await repo.UpdateStateAsync("soroush-plus", "m2", MessageState.Seen);
        var updated = await repo.GetByIdAsync("soroush-plus", "m2");
        Assert.Equal(MessageState.Seen, updated!.State);
    }

    [Fact]
    public async Task Messages_Are_Scoped_By_Adapter()
    {
        var repo = new SqliteMessageRepository(Db());
        await repo.AddAsync("soroush-plus", new Message { Id = "m1", ConversationId = "c1", SentAt = DateTimeOffset.UtcNow, Text = "a" });
        await repo.AddAsync("bale", new Message { Id = "m1", ConversationId = "c1", SentAt = DateTimeOffset.UtcNow, Text = "b" });
        var soroush = await repo.GetPageAsync("soroush-plus", "c1", 10, null);
        var bale = await repo.GetPageAsync("bale", "c1", 10, null);
        Assert.Equal("a", soroush[0].Text);
        Assert.Equal("b", bale[0].Text);
    }

    [Fact]
    public async Task Contact_Search_Works()
    {
        var repo = new SqliteContactRepository(Db());
        await repo.UpsertRangeAsync("soroush-plus",
        [
            new Contact { Id = "1", DisplayName = "مریم رضایی", Phone = "09120000001" },
            new Contact { Id = "2", DisplayName = "احمد", Phone = "09120000002", Username = "ahmad" }
        ]);
        var results = await repo.SearchAsync("soroush-plus", "مریم");
        Assert.Single(results);
        Assert.Equal("مریم رضایی", results[0].DisplayName);
    }
}

public class LogMaskingTests
{
    [Fact]
    public void MaskPhoneNumbers_Hides_Iranian_Mobile()
    {
        var masked = LoggingSetup.MaskedFileSink.MaskPhoneNumbers("ارسال کد به 09121234567 انجام شد");
        Assert.DoesNotContain("09121234567", masked);
        Assert.Contains("091", masked);
    }

    [Fact]
    public void Mask_Hides_Sensitive_Properties()
    {
        var parser = new Serilog.Parsing.MessageTemplateParser();
        var template = parser.Parse("ورود با شماره {phone} و کد {code}");
        var ev = new Serilog.Events.LogEvent(
            DateTimeOffset.UtcNow, Serilog.Events.LogEventLevel.Information, null, template,
            new[]
            {
                new Serilog.Events.LogEventProperty("phone", new Serilog.Events.ScalarValue("09121234567")),
                new Serilog.Events.LogEventProperty("code", new Serilog.Events.ScalarValue("12345"))
            });
        var masked = LoggingSetup.MaskedFileSink.Mask(ev);
        var rendered = masked.RenderMessage();
        Assert.DoesNotContain("09121234567", rendered);
        Assert.DoesNotContain("12345", rendered);
    }
}
