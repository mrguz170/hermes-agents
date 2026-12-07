using CoreBridge.Application.Auditing;
using CoreBridge.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CoreBridge.Infrastructure.Persistence;

public sealed class CoreBridgeDbContext(
    DbContextOptions<CoreBridgeDbContext> options,
    TimeProvider timeProvider,
    IAuditActor auditActor) : DbContext(options)
{
    public const string PlatformSchema = "platform";
    public const string TenantSchema = "tenant";

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RbacChange> RbacChanges => Set<RbacChange>();
    public DbSet<OwnerPanelSession> OwnerPanelSessions => Set<OwnerPanelSession>();
    public DbSet<Operation> Operations => Set<Operation>();
    public DbSet<UsageLog> UsageLogs => Set<UsageLog>();
    public DbSet<Deployment> Deployments => Set<Deployment>();
    public DbSet<EventType> EventTypes => Set<EventType>();
    public DbSet<ZoneSurcharge> ZoneSurcharges => Set<ZoneSurcharge>();
    public DbSet<Musician> Musicians => Set<Musician>();
    public DbSet<BlockedDate> BlockedDates => Set<BlockedDate>();
    public DbSet<BookingDraft> BookingDrafts => Set<BookingDraft>();
    public DbSet<EventRequest> EventRequests => Set<EventRequest>();

    public override int SaveChanges()
    {
        StampAudit();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampAudit();
        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("cat_tenants", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Code).HasMaxLength(100);
            entity.HasIndex(x => x.Code).IsUnique().HasFilter("code IS NOT NULL");
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.MonthlyQuotaAmount).HasPrecision(18, 2);
            entity.Property(x => x.MonthlyQuotaCurrency).HasMaxLength(3);
            entity.Property(x => x.ContactName).HasMaxLength(200);
            entity.Property(x => x.ContactPhone).HasMaxLength(50);
            entity.Property(x => x.ContactEmail).HasMaxLength(200);
            entity.Property(x => x.CalendarId).HasMaxLength(200);
            entity.Property(x => x.TimeZone).HasMaxLength(100);
        });

        modelBuilder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("cat_api_keys", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.KeyHash).IsUnique();
            entity.Property(x => x.KeyHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Prefix).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Audience).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.RoleDefinition).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("cat_roles", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("cat_permissions", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Resource).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Scope).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Description).HasMaxLength(500);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("cat_role_permissions", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            entity.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RbacChange>(entity =>
        {
            entity.ToTable("info_rbac_changes", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.CreatedAt);
            entity.Property(x => x.ChangeType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(1000);
            entity.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ApiKey).WithMany().HasForeignKey(x => x.ApiKeyId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OwnerPanelSession>(entity =>
        {
            entity.ToTable("info_owner_panel_sessions", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.ExpiresAt);
            entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CsrfTokenHash).HasMaxLength(64).IsRequired();
            entity.HasOne(x => x.ApiKey).WithMany().HasForeignKey(x => x.ApiKeyId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Operation>(entity =>
        {
            entity.ToTable("info_operations", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.TenantId, x.OccurredAt });
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Total).HasPrecision(18, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).HasDefaultValue("USD").IsRequired();
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UsageLog>(entity =>
        {
            entity.ToTable("info_usage_logs", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.TenantId, x.OccurredAt });
            entity.HasIndex(x => new { x.TenantId, x.Source, x.ExternalKey }).IsUnique();
            entity.Property(x => x.Source).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ExternalKey).HasMaxLength(64);
            entity.Property(x => x.Model).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CostAmount).HasPrecision(18, 6);
            entity.Property(x => x.CostCurrency).HasMaxLength(3);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Deployment>(entity =>
        {
            entity.ToTable("info_deployments", PlatformSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.Property(x => x.Hostname).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Environment).HasMaxLength(50).IsRequired();
            entity.Property(x => x.AppVersion).HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<EventType>(entity =>
        {
            entity.ToTable("cat_event_types", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
            entity.Property(x => x.IncludesText).HasMaxLength(500).IsRequired();
            entity.Property(x => x.BasePriceMxn).HasPrecision(18, 2);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ZoneSurcharge>(entity =>
        {
            entity.ToTable("cat_zone_surcharges", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Percent).HasPrecision(5, 2);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Musician>(entity =>
        {
            entity.ToTable("cat_musicians", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(50);
            entity.HasIndex(x => new { x.TenantId, x.DisplayOrder });
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BlockedDate>(entity =>
        {
            entity.ToTable("info_blocked_dates", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => new { x.TenantId, x.Date }).IsUnique();
            entity.Property(x => x.Reason).HasMaxLength(200);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BookingDraft>(entity =>
        {
            entity.ToTable("info_booking_drafts", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.Folio).IsUnique();
            entity.Property(x => x.Folio).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ConfirmationCode).HasMaxLength(10).IsRequired();
            entity.Property(x => x.EventTypeCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.EventTypeName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ZoneCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ZoneName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.City).HasMaxLength(150).IsRequired();
            entity.Property(x => x.RequesterName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.RequesterContact).HasMaxLength(200).IsRequired();
            entity.Property(x => x.BasePriceMxn).HasPrecision(18, 2);
            entity.Property(x => x.SurchargePercent).HasPrecision(5, 2);
            entity.Property(x => x.SurchargeAmountMxn).HasPrecision(18, 2);
            entity.Property(x => x.EstimatedTotalMxn).HasPrecision(18, 2);
            entity.Property(x => x.ApprovedTotalMxn).HasPrecision(18, 2);
            entity.Property(x => x.VenueName).HasMaxLength(200);
            entity.Property(x => x.VenueAddress).HasMaxLength(300);
            entity.Property(x => x.Latitude).HasPrecision(10, 7);
            entity.Property(x => x.Longitude).HasPrecision(10, 7);
            entity.Property(x => x.ApprovalNotes).HasMaxLength(500);
            entity.Property(x => x.ReviewedBy).HasMaxLength(100);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EventRequest>(entity =>
        {
            entity.ToTable("info_event_requests", TenantSchema);
            entity.HasKey(x => x.Id);
            AuditConfig(entity);
            entity.HasIndex(x => x.Folio).IsUnique();
            entity.Property(x => x.Folio).HasMaxLength(40).IsRequired();
            entity.Property(x => x.EventTypeName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ZoneCode).HasMaxLength(50).IsRequired();
            entity.Property(x => x.City).HasMaxLength(150).IsRequired();
            entity.Property(x => x.RequesterName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.RequesterContact).HasMaxLength(200).IsRequired();
            entity.Property(x => x.EstimatedTotalMxn).HasPrecision(18, 2);
            entity.Property(x => x.VenueName).HasMaxLength(200);
            entity.Property(x => x.VenueAddress).HasMaxLength(300);
            entity.Property(x => x.Latitude).HasPrecision(10, 7);
            entity.Property(x => x.Longitude).HasPrecision(10, 7);
            entity.Property(x => x.CalendarEventId).HasMaxLength(200);
            entity.Property(x => x.CalendarEventLink).HasMaxLength(500);
            entity.Property(x => x.DecisionNotes).HasMaxLength(500);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void StampAudit()
    {
        var now = timeProvider.GetUtcNow();
        var actor = auditActor.Name;
        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAt == default)
                    entry.Entity.CreatedAt = now;
                if (entry.Entity.CreatedBy is "sistema")
                    entry.Entity.CreatedBy = actor;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = actor;
            }
        }
    }

    private static void AuditConfig<T>(EntityTypeBuilder<T> entity) where T : AuditableEntity
    {
        entity.HasQueryFilter(x => x.IsActive);
        entity.Property(x => x.IsActive).HasDefaultValue(true);
        entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        entity.Property(x => x.CreatedBy).HasMaxLength(100).HasDefaultValue("sistema");
        entity.Property(x => x.UpdatedBy).HasMaxLength(100);
    }
}
