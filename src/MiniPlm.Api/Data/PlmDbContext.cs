using Microsoft.EntityFrameworkCore;
using MiniPlm.Api.Domain.Entities;

namespace MiniPlm.Api.Data;

/// <summary>
/// Normalized Relational Database Schema (Code-First EF Core).
/// Demonstrates unique constraints, self-referencing many-to-many (BomEdge),
/// cascade control, and indexing for fast lookups.
/// </summary>
public class PlmDbContext : DbContext
{
    public PlmDbContext(DbContextOptions<PlmDbContext> options) : base(options) { }

    public DbSet<Part> Parts => Set<Part>();
    public DbSet<PartRevision> PartRevisions => Set<PartRevision>();
    public DbSet<BomEdge> BomEdges => Set<BomEdge>();
    public DbSet<ChangeRequest> ChangeRequests => Set<ChangeRequest>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Part>(entity =>
        {
            entity.ToTable("Parts");
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.PartNumber).IsUnique();
            entity.HasIndex(p => p.Status);
            entity.Property(p => p.PartNumber).IsRequired().HasMaxLength(40);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(150);
            entity.Property(p => p.Description).HasMaxLength(1000);
            entity.Property(p => p.CurrentRevision).IsRequired().HasMaxLength(20);
            entity.Property(p => p.UnitOfMeasure).HasMaxLength(20);
            entity.Property(p => p.UnitCost).HasPrecision(14, 2);
            entity.Property(p => p.WeightKg).HasPrecision(12, 4);
        });

        modelBuilder.Entity<PartRevision>(entity =>
        {
            entity.ToTable("PartRevisions");
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => new { r.PartId, r.RevisionCode }).IsUnique();
            entity.Property(r => r.RevisionCode).IsRequired().HasMaxLength(20);
            entity.Property(r => r.NameSnapshot).IsRequired().HasMaxLength(150);
            entity.Property(r => r.DescriptionSnapshot).HasMaxLength(1000);
            entity.Property(r => r.UnitCostSnapshot).HasPrecision(14, 2);
            entity.Property(r => r.WeightKgSnapshot).HasPrecision(12, 4);
            entity.Property(r => r.ChangeSummary).HasMaxLength(500);
            entity.Property(r => r.Author).HasMaxLength(100);

            entity.HasOne(r => r.Part)
                .WithMany(p => p.Revisions)
                .HasForeignKey(r => r.PartId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BomEdge>(entity =>
        {
            entity.ToTable("BomEdges");
            entity.HasKey(e => e.Id);
            // Prevent duplicate parent-child edges in the same assembly
            entity.HasIndex(e => new { e.ParentPartId, e.ChildPartId }).IsUnique();
            entity.HasIndex(e => e.ChildPartId);
            entity.Property(e => e.ReferenceNote).HasMaxLength(200);

            entity.HasOne(e => e.ParentPart)
                .WithMany(p => p.ChildLinks)
                .HasForeignKey(e => e.ParentPartId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ChildPart)
                .WithMany(p => p.ParentLinks)
                .HasForeignKey(e => e.ChildPartId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ChangeRequest>(entity =>
        {
            entity.ToTable("ChangeRequests");
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.EcrNumber).IsUnique();
            entity.HasIndex(c => c.Status);
            entity.Property(c => c.EcrNumber).IsRequired().HasMaxLength(30);
            entity.Property(c => c.Title).IsRequired().HasMaxLength(200);
            entity.Property(c => c.Reason).HasMaxLength(1000);
            entity.Property(c => c.RequestedBy).IsRequired().HasMaxLength(100);
            entity.Property(c => c.ProposedName).HasMaxLength(150);
            entity.Property(c => c.ProposedDescription).HasMaxLength(1000);
            entity.Property(c => c.ProposedUnitCost).HasPrecision(14, 2);
            entity.Property(c => c.ProposedWeightKg).HasPrecision(12, 4);
            entity.Property(c => c.Reviewer).HasMaxLength(100);
            entity.Property(c => c.ReviewNotes).HasMaxLength(500);

            entity.HasOne(c => c.Part)
                .WithMany(p => p.ChangeRequests)
                .HasForeignKey(c => c.PartId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => a.TimestampUtc);
            entity.Property(a => a.EntityType).IsRequired().HasMaxLength(40);
            entity.Property(a => a.EntityCode).IsRequired().HasMaxLength(40);
            entity.Property(a => a.Action).IsRequired().HasMaxLength(60);
            entity.Property(a => a.Details).HasMaxLength(1000);
            entity.Property(a => a.PerformedBy).HasMaxLength(100);
        });
    }
}
