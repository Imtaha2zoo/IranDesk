using Microsoft.Data.Sqlite;
using Serilog;

namespace IranDesk.Infrastructure.Database;

/// <summary>
/// مدیریت اتصال SQLite و ایجاد شِمای نسخه‌دار. همهٔ دسترسی‌ها از طریق این کلاس است
/// تا وضعیت اتصال و تراکنش‌ها متمرکز و قابل تست باشند.
/// </summary>
public sealed class IranDeskDatabase : IDisposable
{
    private readonly string _connectionString;
    private readonly ILogger? _logger;
    private SqliteConnection? _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public IranDeskDatabase(string databasePath, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var dir = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();
        _logger = logger;
    }

    /// <summary>اتصال مشترک برنامه (ایجاد در صورت نیاز).</summary>
    public SqliteConnection Open()
    {
        if (_connection is not null) return _connection;
        _connection = new SqliteConnection(_connectionString);
        _connection.Open();
        // WAL برای عملکرد بهتر و دسترسی هم‌زمان خواندن/نوشتن
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
        cmd.ExecuteNonQuery();
        return _connection;
    }

    /// <summary>ایجاد شِما در صورت نبود. idempotent است.</summary>
    public void Initialize()
    {
        var conn = Open();
        using var gate = AutoGate();
        var sql = """
            CREATE TABLE IF NOT EXISTS schema_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS sessions (
                adapter_id TEXT NOT NULL,
                protected_blob BLOB NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                PRIMARY KEY (adapter_id)
            );

            CREATE TABLE IF NOT EXISTS conversations (
                adapter_id TEXT NOT NULL,
                id TEXT NOT NULL,
                type INTEGER NOT NULL,
                title TEXT NOT NULL DEFAULT '',
                last_message_preview TEXT,
                last_activity_at_utc INTEGER,
                unread_count INTEGER NOT NULL DEFAULT 0,
                member_count INTEGER,
                avatar_path TEXT,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (adapter_id, id)
            );

            CREATE TABLE IF NOT EXISTS messages (
                adapter_id TEXT NOT NULL,
                id TEXT NOT NULL,
                conversation_id TEXT NOT NULL,
                sender_id TEXT NOT NULL DEFAULT '',
                sender_name TEXT NOT NULL DEFAULT '',
                text TEXT,
                sent_at_utc INTEGER NOT NULL,
                state INTEGER NOT NULL,
                is_outgoing INTEGER NOT NULL DEFAULT 0,
                attachments_json TEXT,
                PRIMARY KEY (adapter_id, id)
            );
            CREATE INDEX IF NOT EXISTS idx_messages_conv_time
                ON messages (adapter_id, conversation_id, sent_at_utc DESC);

            CREATE TABLE IF NOT EXISTS contacts (
                adapter_id TEXT NOT NULL,
                id TEXT NOT NULL,
                display_name TEXT NOT NULL DEFAULT '',
                phone TEXT NOT NULL DEFAULT '',
                username TEXT,
                avatar_path TEXT,
                PRIMARY KEY (adapter_id, id)
            );
            """;
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
        _logger?.Information("شِمای دیتابیس ایران‌دسک آماده است.");
    }

    /// <summary>قفل ساده برای عملیات چند مرحله‌ای.</summary>
    public IDisposable AutoGate()
    {
        _gate.Wait();
        return new GateToken(_gate);
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _gate.Dispose();
    }

    private sealed class GateToken(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
        internal SemaphoreSlim Gate => gate;
    }
}
