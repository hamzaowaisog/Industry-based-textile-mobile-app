using HamzaTex.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace HamzaTex.Api.Helpers;

/// <summary>
/// Shared helpers on <see cref="ApplicationDbContext"/> used across services.
/// Single source of truth — call these instead of repeating the query.
/// </summary>
public static class DbContextExtensions
{
    /// <summary>
    /// Resolves the configured Hijri calendar offset (days), or 0 when no <c>SystemSetting</c> row exists.
    /// Was previously re-queried inline in 7 services (13 call sites) — centralized here.
    /// </summary>
    public static async Task<int> GetHijriOffsetAsync(this ApplicationDbContext db) =>
        (await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync())?.HijriOffsetDays ?? 0;

    /// <summary>
    /// Locks the client rows until the current transaction ends, so work that changes what a client owes or has paid
    /// (deliver, cancel, pay, reverse) runs one at a time per client. Call it first in the transaction: taking another
    /// lock before it can deadlock, and reading before it can return allocations from before the wait.
    /// </summary>
    public static async Task LockClientsAsync(this ApplicationDbContext db, params int?[] clientIds)
    {
        foreach (var id in clientIds.OfType<int>().Distinct().Order()) // fixed lock order prevents deadlocks
            await db.Clients.Where(c => c.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Name, c => c.Name)); // changes nothing; the UPDATE takes the lock
    }
}
