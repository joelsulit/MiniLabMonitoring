using Npgsql;
using MiniLabMonitoring.Configuration;

namespace MiniLabMonitoring.Data;

// [OOP: Abstraction] Hides how connections and transactions are opened: repositories just call OpenAsync / InTransactionAsync.
// [OOP: Structure] Database plumbing lives here, in one place, instead of being repeated in every class.
/// <summary>Creates connections and runs groups of statements inside one transaction.</summary>
public static class DatabaseConnection
{
    public static async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(AppSettings.ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>Runs the work in one transaction: everything is saved together, or nothing is.</summary>
    public static async Task<T> InTransactionAsync<T>(Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> work)
    {
        await using var conn = await OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            T result = await work(conn, tx);
            await tx.CommitAsync();
            return result;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public static Task RunInTransactionAsync(Func<NpgsqlConnection, NpgsqlTransaction, Task> work) =>
        InTransactionAsync<bool>(async (c, t) => { await work(c, t); return true; });
}
