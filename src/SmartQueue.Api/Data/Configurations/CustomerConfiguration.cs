using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartQueue.Api.Models;

namespace SmartQueue.Api.Data.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", t =>
        {
            t.HasCheckConstraint("ck_customers_name_not_blank", "char_length(btrim(\"name\")) > 0");
            t.HasCheckConstraint(
                "ck_customers_status",
                "\"status\" IN ('Waiting', 'Serving', 'Completed', 'Cancelled')");
            t.HasCheckConstraint("ck_customers_counter_positive", "\"counter\" IS NULL OR \"counter\" >= 1");
            t.HasCheckConstraint(
                "ck_customers_serving_has_counter",
                "\"status\" <> 'Serving' OR \"counter\" IS NOT NULL");
        });

        builder.HasKey(c => c.Id).HasName("pk_customers");

        builder.Property(c => c.Id)
            .HasColumnName("id")
            .UseIdentityAlwaysColumn();

        builder.Property(c => c.Name)
            .HasColumnName("name")
            .HasMaxLength(Customer.NameMaxLength)
            .IsRequired();

        builder.Property(c => c.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(c => c.Counter).HasColumnName("counter");
        builder.Property(c => c.CreatedAt).HasColumnName("created_at");
        builder.Property(c => c.CalledAt).HasColumnName("called_at");
        builder.Property(c => c.CompletedAt).HasColumnName("completed_at");

        // DB-level guarantee: a counter serves at most one customer at a time.
        builder.HasIndex(c => c.Counter)
            .HasDatabaseName("ux_customers_counter_serving")
            .IsUnique()
            .HasFilter("\"status\" = 'Serving'");

        builder.HasIndex(c => c.Id)
            .HasDatabaseName("ix_customers_waiting")
            .HasFilter("\"status\" = 'Waiting'");
    }
}
