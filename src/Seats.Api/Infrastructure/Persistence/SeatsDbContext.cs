using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Seats.Api.Infrastructure.Persistence;

public sealed class SeatsDbContext(DbContextOptions<SeatsDbContext> options) : DbContext(options)
{
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Event>(b =>
        {
            b.ToTable("events", t =>
            {
                t.HasCheckConstraint("events_title_valid", "char_length(btrim(title)) BETWEEN 1 AND 150");
                t.HasCheckConstraint("events_capacity_valid", "capacity BETWEEN 1 AND 10000");
            });
            b.HasKey(e => e.Id);
            b.Property(e => e.Id).ValueGeneratedNever();
            b.Property(e => e.Title).HasMaxLength(150).IsRequired();
            b.HasIndex(e => new { e.StartsAt, e.Id }).HasDatabaseName("events_start_order");
            b.HasMany(e => e.Registrations).WithOne().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Registration>(b =>
        {
            b.ToTable("registrations", t =>
            {
                t.HasCheckConstraint("registrations_name_valid", "char_length(btrim(name)) BETWEEN 1 AND 100");
                t.HasCheckConstraint("registrations_email_valid", "char_length(email_normalized) BETWEEN 3 AND 254 AND email_normalized = btrim(email_normalized)");
                t.HasCheckConstraint("registrations_session_hash_valid", "owner_session_hash ~ '^[0-9a-f]{64}$'");
                t.HasCheckConstraint("registrations_status_valid", "status IN ('CONFIRMED', 'WAITLISTED', 'CANCELLED')");
                t.HasCheckConstraint("registrations_cancellation_consistent", "(status = 'CANCELLED' AND cancelled_at IS NOT NULL) OR (status IN ('CONFIRMED', 'WAITLISTED') AND cancelled_at IS NULL)");
            });
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).UseIdentityAlwaysColumn().HasIdentityOptions(numbersToCache: 1);
            b.Property(r => r.Name).HasMaxLength(100).IsRequired();
            b.Property(r => r.EmailNormalized).HasMaxLength(254).IsRequired();
            b.Property(r => r.OwnerSessionHash).HasMaxLength(64).IsRequired();
            b.Property(r => r.Status).HasMaxLength(10).IsRequired();
            b.HasIndex(r => new { r.EventId, r.EmailNormalized }).IsUnique()
                .HasFilter("status IN ('CONFIRMED', 'WAITLISTED')").HasDatabaseName("registrations_one_active_email");
            b.HasIndex(r => new { r.EventId, r.Status, r.Id }).HasDatabaseName("registrations_event_status_order");
        });
        foreach (var entity in model.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                property.SetColumnName(Regex.Replace(property.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant());
    }
}
