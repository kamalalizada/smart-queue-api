using Microsoft.EntityFrameworkCore;
using SmartQueue.Api.Contracts;
using SmartQueue.Api.Data;
using SmartQueue.Api.Models;

namespace SmartQueue.Api.Services;

public enum CancelResult
{
    Cancelled,
    NotFound,
    NotWaiting
}

public sealed class QueueService(QueueDbContext db, TimeProvider clock)
{
    public async Task<CustomerResponse> AddAsync(string name, CancellationToken ct)
    {
        var customer = Customer.Create(name, Now());

        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);

        return CustomerResponse.From(customer, await GetPositionAsync(customer.Id, ct));
    }

    public async Task<QueueResponse> GetQueueAsync(CancellationToken ct)
    {
        var active = await db.Customers
            .AsNoTracking()
            .Where(c => c.Status == CustomerStatus.Waiting || c.Status == CustomerStatus.Serving)
            .OrderBy(c => c.Id)
            .ToListAsync(ct);

        var serving = active
            .Where(c => c.Status == CustomerStatus.Serving)
            .OrderBy(c => c.Counter)
            .Select(c => CustomerResponse.From(c))
            .ToList();

        var waiting = active
            .Where(c => c.Status == CustomerStatus.Waiting)
            .Select((c, index) => CustomerResponse.From(c, position: index + 1))
            .ToList();

        return new QueueResponse(serving, waiting);
    }

    public async Task<CustomerResponse?> GetByIdAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return null;
        }

        var position = customer.Status == CustomerStatus.Waiting
            ? await GetPositionAsync(customer.Id, ct)
            : (int?)null;

        return CustomerResponse.From(customer, position);
    }

    /// <summary>
    /// Completes the counter's current customer and hands it the first waiting one.
    /// Returns null when nobody is waiting.
    /// </summary>
    public async Task<CustomerResponse?> CallNextAsync(int counter, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Serializes /next calls for the same counter (released on commit/rollback).
        // Different counters still run in parallel.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({(long)counter})", ct);

        var now = Now();

        var current = await db.Customers
            .SingleOrDefaultAsync(c => c.Status == CustomerStatus.Serving && c.Counter == counter, ct);
        if (current is not null)
        {
            current.Complete(now);
            await db.SaveChangesAsync(ct);
        }

        // FOR UPDATE locks the row until commit; SKIP LOCKED makes a parallel call
        // for another counter take the next free customer instead of waiting or
        // getting the same one.
        var next = (await db.Customers
            .FromSql($"""
                SELECT * FROM customers
                WHERE status = 'Waiting'
                ORDER BY id
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct))
            .SingleOrDefault();

        if (next is not null)
        {
            next.StartServing(counter, now);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);

        return next is null ? null : CustomerResponse.From(next);
    }

    public async Task<CancelResult> CancelAsync(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Lock the row so a parallel /next cannot call this customer between our check and update.
        var customer = (await db.Customers
            .FromSql($"SELECT * FROM customers WHERE id = {id} FOR UPDATE")
            .ToListAsync(ct))
            .SingleOrDefault();

        if (customer is null)
        {
            return CancelResult.NotFound;
        }

        if (!customer.CanBeCancelled)
        {
            return CancelResult.NotWaiting;
        }

        customer.Cancel();
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return CancelResult.Cancelled;
    }

    private async Task<int> GetPositionAsync(int id, CancellationToken ct) =>
        await db.Customers.CountAsync(c => c.Status == CustomerStatus.Waiting && c.Id < id, ct) + 1;

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;
}
