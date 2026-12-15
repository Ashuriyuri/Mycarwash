
using carwash.domain.entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace carwash.infrastructure.Data
{
    public class MasterCrmDbContext : IdentityDbContext
    {
        public DbSet<Company> Companies => Set<Company>();

        public DbSet<CompanyDatabase> CompanyDatabases => Set<CompanyDatabase>();

        public DbSet<Device> Devices => Set<Device>();

        public DbSet<SuperAdminAuditLog> SuperAdminAuditLogs => Set<SuperAdminAuditLog>();

        public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();

        public DbSet<SubscriptionPlanEntitlement> SubscriptionPlanEntitlements => Set<SubscriptionPlanEntitlement>();

        public DbSet<TenantSubscription> TenantSubscriptions => Set<TenantSubscription>();

        public DbSet<SubscriptionPayment> SubscriptionPayments => Set<SubscriptionPayment>();

        public DbSet<EmailNotificationLog> EmailNotificationLogs => Set<EmailNotificationLog>();

        public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();

        public DbSet<TermsAndConditions> TermsAndConditions => Set<TermsAndConditions>();

        public DbSet<TermsAcceptance> TermsAcceptances => Set<TermsAcceptance>();

        public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();

        public MasterCrmDbContext(DbContextOptions<MasterCrmDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Company>(entity =>
            {
                entity.HasKey(x => x.CompanyId);

                entity.Property(x => x.CompanyCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.CompanyName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasIndex(x => x.CompanyCode)
                    .IsUnique();
            });

            builder.Entity<CompanyDatabase>(entity =>
            {
                entity.HasKey(x => x.CompanyDatabaseID);

                entity.Property(x => x.ServerName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.DatabaseName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Device>(entity =>
            {
                entity.HasKey(x => x.DeviceId);

                entity.Property(x => x.DeviceCode)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(x => x.DeviceName)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.HasOne(x => x.Company)
                    .WithMany(x => x.Devices)
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.CompanyId, x.DeviceCode })
                    .IsUnique();
            });

            builder.Entity<SuperAdminAuditLog>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Action)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.UserId)
                    .HasMaxLength(450);

                entity.Property(x => x.UserEmail)
                    .HasMaxLength(256);

                entity.Property(x => x.TargetRecord)
                    .HasMaxLength(256);

                entity.Property(x => x.Result)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.IpAddress)
                    .HasMaxLength(50);

                entity.Property(x => x.Details)
                    .HasMaxLength(1000);
            });

            builder.Entity<SubscriptionPlan>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
                entity.Property(x => x.Code).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.Property(x => x.PriceMonthly).HasPrecision(18, 2);
                entity.Property(x => x.PriceYearly).HasPrecision(18, 2);
                entity.HasIndex(x => x.Code).IsUnique();
            });

            builder.Entity<SubscriptionPlanEntitlement>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.ModuleKey).HasMaxLength(80).IsRequired();
                entity.Property(x => x.ModuleName).HasMaxLength(150).IsRequired();

                entity.HasOne(x => x.SubscriptionPlan)
                    .WithMany(p => p.Entitlements)
                    .HasForeignKey(x => x.SubscriptionPlanId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => new { x.SubscriptionPlanId, x.ModuleKey })
                    .IsUnique();
            });

            builder.Entity<TenantSubscription>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.BillingPeriod).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Amount).HasPrecision(18, 2);
                entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
                entity.Property(x => x.PaymentStatus).HasMaxLength(50).IsRequired();

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.SubscriptionPlan)
                    .WithMany()
                    .HasForeignKey(x => x.SubscriptionPlanId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<SubscriptionPayment>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Amount).HasPrecision(18, 2);
                entity.Property(x => x.PaymentStatus).HasMaxLength(50).IsRequired();
                entity.Property(x => x.PaymentReference).HasMaxLength(100);
                entity.Property(x => x.PaymentMethod).HasMaxLength(50);
                entity.Property(x => x.Notes).HasMaxLength(500);
                entity.Property(x => x.RecordedByUserId).HasMaxLength(450);

                entity.HasOne(x => x.TenantSubscription)
                    .WithMany()
                    .HasForeignKey(x => x.TenantSubscriptionId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<EmailNotificationLog>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.RecipientEmail).HasMaxLength(256).IsRequired();
                entity.Property(x => x.Subject).HasMaxLength(256).IsRequired();
                entity.Property(x => x.NotificationType).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
                entity.Property(x => x.TriggeredBy).HasMaxLength(100).IsRequired();
                entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
            });

            builder.Entity<BackupHistory>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.FileName).HasMaxLength(256).IsRequired();
                entity.Property(x => x.BackupType).HasMaxLength(50).IsRequired();
                entity.Property(x => x.TargetDatabase).HasMaxLength(200).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
                entity.Property(x => x.StorageLocation).HasMaxLength(500).IsRequired();
                entity.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
                entity.Property(x => x.Details).HasMaxLength(1000);
            });

            builder.Entity<TermsAndConditions>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
                entity.Property(x => x.Version).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(50).IsRequired();
                entity.Property(x => x.CreatedByUserId).HasMaxLength(450).IsRequired();
            });

            builder.Entity<TermsAcceptance>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.AcceptedByUserId).HasMaxLength(450).IsRequired();
                entity.Property(x => x.AcceptanceStatus).HasMaxLength(50).IsRequired();
                entity.Property(x => x.IpAddress).HasMaxLength(50);

                entity.HasOne(x => x.Terms)
                    .WithMany(x => x.Acceptances)
                    .HasForeignKey(x => x.TermsId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<PlatformSetting>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Key).HasMaxLength(100).IsRequired();
                entity.Property(x => x.Value).HasMaxLength(1000).IsRequired();
                entity.Property(x => x.Category).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.HasIndex(x => x.Key).IsUnique();
            });
        }
    }
}
