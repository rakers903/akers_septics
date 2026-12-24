using AkersSeptics.Core.Estimator;
using AkersSeptics.Core.Leads;
using AkersSeptics.Core.Outbox;
using AkersSeptics.Core.Scheduling;
using AkersSeptics.Core.Staffing;
using AkersSeptics.Core.Texting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AkersSeptics.Data;

/// <summary>
/// EF Core context for the website database (not the system of record).
/// Per project_start_revised.md: Markate remains the system of record for
/// customers and jobs. This database holds estimator rules, content, the
/// message log, idempotency keys, and the outbox of pending CRM writes.
/// Entity sets are added incrementally as each Features/NN-*.md slice is
/// implemented (see Section 7 of the PRD for the full target schema).
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ManualReviewItem> ManualReviewItems => Set<ManualReviewItem>();

    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    public DbSet<Lead> Leads => Set<Lead>();

    public DbSet<Consent> Consents => Set<Consent>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<SlotHold> SlotHolds => Set<SlotHold>();

    public DbSet<EstimateRule> EstimateRules => Set<EstimateRule>();

    public DbSet<EstimateModifier> EstimateModifiers => Set<EstimateModifier>();

    public DbSet<Estimate> Estimates => Set<Estimate>();

    public DbSet<StaffUser> StaffUsers => Set<StaffUser>();

    public DbSet<TextThread> TextThreads => Set<TextThread>();

    public DbSet<TextMessage> TextMessages => Set<TextMessage>();

    public DbSet<CannedReply> CannedReplies => Set<CannedReply>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.MessageType).HasMaxLength(200).IsRequired();
            entity.Property(o => o.Payload).IsRequired();
            entity.HasIndex(o => o.IdempotencyKey).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
            entity.HasIndex(o => new { o.Status, o.NextAttemptAt });
        });

        modelBuilder.Entity<ManualReviewItem>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.MessageType).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Payload).IsRequired();
            entity.Property(m => m.FailureReason).IsRequired();
        });

        modelBuilder.Entity<WebhookEvent>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Source).HasMaxLength(100).IsRequired();
            entity.Property(w => w.EventId).HasMaxLength(200).IsRequired();
            entity.HasIndex(w => new { w.Source, w.EventId }).IsUnique();
        });

        modelBuilder.Entity<Lead>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Name).HasMaxLength(200).IsRequired();
            entity.Property(l => l.Phone).HasMaxLength(20).IsRequired();
            entity.Property(l => l.Email).HasMaxLength(320);
            entity.Property(l => l.Source).HasMaxLength(100).IsRequired();
            entity.Property(l => l.MarkateLeadId).HasMaxLength(100);
            entity.Property(l => l.Status).HasConversion<string>().HasMaxLength(50);
            entity.HasIndex(l => l.Phone);
            // Looked up by the /webhooks/zoho dispatch effect to route an
            // inbound Zoho CRM edit back to the local lead that created it.
            entity.HasIndex(l => l.MarkateLeadId);
        });

        modelBuilder.Entity<Consent>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Phone).HasMaxLength(20).IsRequired();
            entity.Property(c => c.ConsentText).IsRequired();
            entity.Property(c => c.Source).HasMaxLength(100).IsRequired();
            entity.Property(c => c.IpAddress).HasMaxLength(45).IsRequired();
            entity.HasIndex(c => c.Phone);
        });

        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Address).HasMaxLength(500).IsRequired();
            entity.Property(a => a.ServiceAreaZip).HasMaxLength(10).IsRequired();
            entity.Property(a => a.Name).HasMaxLength(200).IsRequired();
            entity.Property(a => a.Phone).HasMaxLength(20).IsRequired();
            entity.Property(a => a.Email).HasMaxLength(320);
            entity.Property(a => a.Source).HasMaxLength(100).IsRequired();
            entity.Property(a => a.MarkateJobId).HasMaxLength(100);
            entity.Property(a => a.ManageToken).HasMaxLength(64).IsRequired();
            entity.HasIndex(a => a.ManageToken).IsUnique();
            entity.HasIndex(a => a.Phone);
        });

        modelBuilder.Entity<SlotHold>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.Property(h => h.ServiceAreaZip).HasMaxLength(10).IsRequired();
            entity.Property(h => h.HolderSessionId).HasMaxLength(100).IsRequired();
            entity.HasIndex(h => new { h.ServiceAreaZip, h.WindowStart, h.WindowEnd });
        });

        modelBuilder.Entity<EstimateRule>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.BaseLow).HasColumnType("numeric(10,2)");
            entity.Property(r => r.BaseHigh).HasColumnType("numeric(10,2)");
            entity.Property(r => r.MinimumSpread).HasColumnType("numeric(10,2)");
            entity.HasIndex(r => new { r.RepairType, r.IsActive });
            entity.HasMany(r => r.Modifiers)
                .WithOne(m => m.EstimateRule)
                .HasForeignKey(m => m.EstimateRuleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EstimateModifier>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Trigger).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Reason).HasMaxLength(500).IsRequired();
            entity.Property(m => m.LowDelta).HasColumnType("numeric(10,2)");
            entity.Property(m => m.HighDelta).HasColumnType("numeric(10,2)");
            entity.HasIndex(m => new { m.EstimateRuleId, m.Trigger });
        });

        modelBuilder.Entity<Estimate>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AnswersJson).IsRequired();
            entity.Property(e => e.Low).HasColumnType("numeric(10,2)");
            entity.Property(e => e.High).HasColumnType("numeric(10,2)");
            entity.Property(e => e.AppliedModifierIds).IsRequired();
            entity.HasIndex(e => e.LeadId);
        });

        modelBuilder.Entity<StaffUser>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Username).HasMaxLength(100).IsRequired();
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<TextThread>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.CustomerPhone).HasMaxLength(20).IsRequired();
            entity.Property(t => t.CustomerName).HasMaxLength(200);
            entity.Property(t => t.AssignedToDisplayName).HasMaxLength(200);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(t => t.CustomerPhone).IsUnique();
            entity.HasIndex(t => new { t.Status, t.LastMessageAt });
        });

        modelBuilder.Entity<TextMessage>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Direction).HasConversion<string>().HasMaxLength(20);
            entity.Property(m => m.Body).IsRequired();
            entity.Property(m => m.ProviderMessageId).HasMaxLength(100);
            entity.Property(m => m.CannedReplyName).HasMaxLength(200);
            entity.HasIndex(m => new { m.ThreadId, m.CreatedAt });
        });

        modelBuilder.Entity<CannedReply>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).HasMaxLength(100).IsRequired();
            entity.Property(r => r.Body).IsRequired();
        });

        // Npgsql's "timestamp with time zone" column type only accepts
        // DateTimeOffset values whose Offset is exactly zero (it always
        // stores/reads as UTC) — see
        // Npgsql.Internal.Converters.DateTimeOffsetConverter. Every
        // DateTimeOffset in this model up to now happened to already be UTC
        // (TimeProvider.GetUtcNow(), DateTimeOffset.UtcNow), so this never
        // surfaced. That stopped being true the moment GetAvailabilityAsync's
        // timezone fix (zoho-timezone-bug-PAUSED.md) started returning real
        // Zoho slot times tagged with the business's actual Central offset
        // (e.g. -06:00) — SlotHold.WindowStart/WindowEnd and
        // Appointment.WindowStart/WindowEnd then carry that same non-zero
        // offset straight through to EF, and Npgsql throws ArgumentException
        // ("only offset 0 (UTC) is supported") the instant one is saved.
        // Applying ToUniversalTime() in a model-wide value converter (rather
        // than fixing only the scheduling entities) means any current or
        // future DateTimeOffset column is automatically safe for Postgres
        // without every call site needing to remember to normalize first —
        // the wall-clock instant is unchanged, only its string
        // representation's offset changes to +00:00.
        var utcDateTimeOffsetConverter = new ValueConverter<DateTimeOffset, DateTimeOffset>(
            toProvider => toProvider.ToUniversalTime(),
            fromProvider => fromProvider);
        var nullableUtcDateTimeOffsetConverter = new ValueConverter<DateTimeOffset?, DateTimeOffset?>(
            toProvider => toProvider.HasValue ? toProvider.Value.ToUniversalTime() : toProvider,
            fromProvider => fromProvider);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTimeOffset))
                {
                    property.SetValueConverter(utcDateTimeOffsetConverter);
                }
                else if (property.ClrType == typeof(DateTimeOffset?))
                {
                    property.SetValueConverter(nullableUtcDateTimeOffsetConverter);
                }
            }
        }
    }
}
