using CompensationReconciler.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompensationReconciler.Infrastructure.Persistence;

public sealed class ReconcilerDbContext : DbContext
{
    public ReconcilerDbContext(DbContextOptions<ReconcilerDbContext> options)
        : base(options)
    {
    }

    public DbSet<EmployerBatch> EmployerBatches => Set<EmployerBatch>();
    public DbSet<ContributionEntry> ContributionEntries => Set<ContributionEntry>();
    public DbSet<BatchRejection> BatchRejections => Set<BatchRejection>();
    public DbSet<ReconciliationRun> ReconciliationRuns => Set<ReconciliationRun>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EmployerBatch>(entity =>
        {
            entity.ToTable("EmployerBatches");
            entity.HasKey(e => e.BatchId);

            entity.Property(e => e.EmployerCode).HasMaxLength(64).IsRequired();
            entity.Property(e => e.IdempotencyKey).HasMaxLength(128).IsRequired();
            entity.HasIndex(e => e.IdempotencyKey).IsUnique();

            entity.Property(e => e.ExpectedTotal).HasColumnType("decimal(18,2)");

            entity.HasMany(e => e.Entries)
                .WithOne(e => e.Batch)
                .HasForeignKey(e => e.BatchId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Rejections)
                .WithOne(e => e.Batch)
                .HasForeignKey(e => e.BatchId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.ReconciliationRuns)
                .WithOne(e => e.Batch)
                .HasForeignKey(e => e.BatchId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContributionEntry>(entity =>
        {
            entity.ToTable("ContributionEntries");
            entity.HasKey(e => e.EntryId);

            entity.Property(e => e.MemberRef).HasMaxLength(64).IsRequired();
            entity.Property(e => e.EmployeeAmount).HasColumnType("decimal(18,2)");
            entity.Property(e => e.EmployerAmount).HasColumnType("decimal(18,2)");

            entity.HasIndex(e => e.BatchId);
        });

        modelBuilder.Entity<BatchRejection>(entity =>
        {
            entity.ToTable("BatchRejections");
            entity.HasKey(e => e.RejectionId);

            entity.Property(e => e.ErrorCode).HasMaxLength(64).IsRequired();
            entity.Property(e => e.RawPayloadJson).IsRequired();

            entity.HasIndex(e => e.BatchId);
        });

        modelBuilder.Entity<ReconciliationRun>(entity =>
        {
            entity.ToTable("ReconciliationRuns");
            entity.HasKey(e => e.RunId);

            entity.Property(e => e.VarianceAmount).HasColumnType("decimal(18,2)");
            entity.HasIndex(e => e.BatchId);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(e => e.AuditId);

            entity.Property(e => e.Actor).HasMaxLength(128).IsRequired();
            entity.Property(e => e.Action).HasMaxLength(128).IsRequired();
            entity.Property(e => e.EntityType).HasMaxLength(128).IsRequired();
            entity.Property(e => e.EntityId).HasMaxLength(128).IsRequired();
            entity.Property(e => e.CorrelationId).HasMaxLength(128).IsRequired();

            entity.HasIndex(e => e.CorrelationId);
        });
    }
}
