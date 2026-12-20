using IranDesk.Core.Abstractions;
using Microsoft.Data.Sqlite;

namespace IranDesk.Infrastructure.Database;

/// <summary>ذخیرهٔ نشست‌ها: blob رمزنگاری‌شدهٔ DPAPI. کلید احراز هویت هرگز متن ساده نیست.</summary>
public sealed class SqliteSessionStore(IranDeskDatabase db) : ISessionStore
{
    public Task SaveAsync(string adapterId, byte[] protectedBlob, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sessions (adapter_id, protected_blob, updated_at_utc)
            VALUES ($id, $blob, $ts)
            ON CONFLICT(adapter_id) DO UPDATE SET protected_blob = excluded.protected_blob,
                                                   updated_at_utc = excluded.updated_at_utc;
            """;
        cmd.Parameters.AddWithValue("$id", adapterId);
        cmd.Parameters.AddWithValue("$blob", protectedBlob);
        cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task<byte[]?> LoadAsync(string adapterId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT protected_blob FROM sessions WHERE adapter_id = $id;";
        cmd.Parameters.AddWithValue("$id", adapterId);
        var result = cmd.ExecuteScalar();
        return Task.FromResult<byte[]?>(result is byte[] blob ? blob : null);
    }

    public Task ClearAsync(string adapterId, CancellationToken ct = default)
    {
        var conn = db.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM sessions WHERE adapter_id = $id;";
        cmd.Parameters.AddWithValue("$id", adapterId);
        cmd.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}
