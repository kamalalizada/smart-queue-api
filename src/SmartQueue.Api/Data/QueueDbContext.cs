using Microsoft.EntityFrameworkCore;
using SmartQueue.Api.Models;

namespace SmartQueue.Api.Data;

public sealed class QueueDbContext(DbContextOptions<QueueDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QueueDbContext).Assembly);
    }
}
