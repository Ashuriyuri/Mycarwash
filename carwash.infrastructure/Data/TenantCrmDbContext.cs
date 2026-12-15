using System;
using carwash.domain.entities;
using Microsoft.EntityFrameworkCore;

namespace carwash.infrastructure.Data
{
    public class TenantCrmDbContext : DbContext
    {
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Service> Services => Set<Service>();
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<BookingService> BookingServices => Set<BookingService>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<Branch> Branches => Set<Branch>();
        public DbSet<Lead> Leads => Set<Lead>();
        public DbSet<Promotion> Promotions => Set<Promotion>();
        public DbSet<Activity> Activities => Set<Activity>();
        public DbSet<FollowUp> FollowUps => Set<FollowUp>();
        public DbSet<CustomerFeedback> CustomerFeedbacks => Set<CustomerFeedback>();
        public DbSet<CustomerLoyaltyTransaction> CustomerLoyaltyTransactions => Set<CustomerLoyaltyTransaction>();
        public DbSet<CustomerCampaign> CustomerCampaigns => Set<CustomerCampaign>();

        public TenantCrmDbContext(DbContextOptions<TenantCrmDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Customer
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(c => c.CustomerId);
                entity.Property(c => c.CustomerCode).HasMaxLength(50).IsRequired();
                entity.Property(c => c.CustomerName).HasMaxLength(200).IsRequired();
                entity.Property(c => c.ContactNumber).HasMaxLength(50);
                entity.Property(c => c.EmailAddress).HasMaxLength(256);
                entity.Property(c => c.Address).HasMaxLength(500);
                entity.HasIndex(c => c.CustomerCode).IsUnique();
            });

            // 2. Service
            modelBuilder.Entity<Service>(entity =>
            {
                entity.HasKey(s => s.ServiceId);
                entity.Property(s => s.ServiceCode).HasMaxLength(50).IsRequired();
                entity.Property(s => s.ServiceName).HasMaxLength(200).IsRequired();
                entity.Property(s => s.Description).HasMaxLength(1000);
                entity.Property(s => s.Price).HasPrecision(18, 2);
                entity.Property(s => s.DurationMinutes).HasDefaultValue(30);
                entity.HasIndex(s => s.ServiceCode).IsUnique();
            });

            // 3. Employee
            modelBuilder.Entity<Employee>(entity =>
            {
                entity.HasKey(e => e.EmployeeId);
                entity.Property(e => e.EmployeeCode).HasMaxLength(50).IsRequired();
                entity.Property(e => e.EmployeeName).HasMaxLength(200).IsRequired();
                entity.Property(e => e.ContactNumber).HasMaxLength(50);
                entity.Property(e => e.Position).HasMaxLength(100);
                entity.HasIndex(e => e.EmployeeCode).IsUnique();
                entity.HasIndex(e => new { e.BranchId, e.IsActive });

                entity.HasOne(e => e.Branch)
                    .WithMany()
                    .HasForeignKey(e => e.BranchId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // 6. Booking
            modelBuilder.Entity<Booking>(entity =>
            {
                entity.HasKey(b => b.BookingId);
                entity.Property(b => b.BookingCode).HasMaxLength(50).IsRequired();
                entity.Property(b => b.BookingStatus).HasMaxLength(50).IsRequired();
                entity.Property(b => b.DurationMinutes).HasDefaultValue(30);
                entity.Property(b => b.TotalAmount).HasPrecision(18, 2);
                entity.Property(b => b.AppliedPromoCode).HasMaxLength(50);
                entity.Property(b => b.DiscountAmount).HasPrecision(18, 2);
                entity.Property(b => b.PromoRedemptionStatus).HasMaxLength(30);
                entity.Property(b => b.RedeemedLoyaltyPoints).HasDefaultValue(0);

                entity.HasOne(b => b.Customer)
                    .WithMany()
                    .HasForeignKey(b => b.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(b => b.Service)
                    .WithMany()
                    .HasForeignKey(b => b.ServiceId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(b => b.Employee)
                    .WithMany()
                    .HasForeignKey(b => b.EmployeeId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(b => b.Branch)
                    .WithMany()
                    .HasForeignKey(b => b.BranchId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(b => b.BookingCode).IsUnique();
                entity.HasIndex(b => new { b.BranchId, b.BookingDate, b.BookingStatus });
            });

            // 5. Payment
            modelBuilder.Entity<Payment>(entity =>
            {
                entity.HasKey(p => p.PaymentId);
                entity.Property(p => p.Amount).HasPrecision(18, 2);
                entity.Property(p => p.PaymentMethod).HasMaxLength(50).IsRequired();
                entity.Property(p => p.PaymentStatus).HasMaxLength(50).IsRequired();
                entity.Property(p => p.ReferenceNumber).HasMaxLength(100);
                entity.HasIndex(p => p.PaymentStatus);

                entity.HasOne(p => p.Booking)
                    .WithMany(b => b.Payments)
                    .HasForeignKey(p => p.BookingId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // 8. Branch
            modelBuilder.Entity<Branch>(entity =>
            {
                entity.HasKey(br => br.BranchId);
                entity.Property(br => br.BranchName).HasMaxLength(200).IsRequired();
                entity.Property(br => br.BranchAddress).HasMaxLength(500);
            });

            // 9. BookingService (Price-locking junction table)
            modelBuilder.Entity<BookingService>(entity =>
            {
                entity.HasKey(bs => bs.BookingServiceId);
                entity.Property(bs => bs.UnitPrice).HasPrecision(18, 2);
                entity.Property(bs => bs.Subtotal).HasPrecision(18, 2);

                entity.HasOne(bs => bs.Booking)
                    .WithMany(b => b.BookingServices)
                    .HasForeignKey(bs => bs.BookingId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(bs => bs.Service)
                    .WithMany()
                    .HasForeignKey(bs => bs.ServiceId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // 10. Lead
            modelBuilder.Entity<Lead>(entity =>
            {
                entity.HasKey(l => l.LeadId);
                entity.Property(l => l.LeadCode).HasMaxLength(50).IsRequired();
                entity.Property(l => l.CustomerName).HasMaxLength(200).IsRequired();
                entity.Property(l => l.ContactNumber).HasMaxLength(50);
                entity.Property(l => l.EmailAddress).HasMaxLength(256);
                entity.Property(l => l.VehicleModel).HasMaxLength(200);
                entity.Property(l => l.EstimatedValue).HasPrecision(18, 2);
                entity.Property(l => l.LeadSource).HasMaxLength(100);
                entity.Property(l => l.Status).HasMaxLength(50);

                entity.HasOne(l => l.AssignedEmployee)
                    .WithMany()
                    .HasForeignKey(l => l.AssignedEmployeeId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(l => l.ConvertedCustomer)
                    .WithMany()
                    .HasForeignKey(l => l.ConvertedCustomerId)
                    .OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(l => l.LeadCode).IsUnique();
            });

            // 9. Promotion
            modelBuilder.Entity<Promotion>(entity =>
            {
                entity.HasKey(p => p.PromotionId);
                entity.Property(p => p.PromoCode).HasMaxLength(50).IsRequired();
                entity.Property(p => p.Title).HasMaxLength(200).IsRequired();
                entity.Property(p => p.DiscountType).HasMaxLength(50);
                entity.Property(p => p.DiscountValue).HasPrecision(18, 2);
                entity.HasIndex(p => p.PromoCode).IsUnique();
            });

            // 13. Activity
            modelBuilder.Entity<Activity>(entity =>
            {
                entity.HasKey(a => a.ActivityId);
                entity.Property(a => a.ActivityType).HasMaxLength(50);
                entity.Property(a => a.Subject).HasMaxLength(200).IsRequired();
                entity.Property(a => a.Status).HasMaxLength(50);

                entity.HasOne(a => a.Customer)
                    .WithMany()
                    .HasForeignKey(a => a.CustomerId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(a => a.AssignedEmployee)
                    .WithMany()
                    .HasForeignKey(a => a.AssignedEmployeeId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // 14. FollowUp
            modelBuilder.Entity<FollowUp>(entity =>
            {
                entity.HasKey(f => f.FollowUpId);
                entity.Property(f => f.Subject).HasMaxLength(200).IsRequired();
                entity.Property(f => f.Status).HasMaxLength(50);

                entity.HasOne(f => f.Customer)
                    .WithMany()
                    .HasForeignKey(f => f.CustomerId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(f => f.AssignedEmployee)
                    .WithMany()
                    .HasForeignKey(f => f.AssignedEmployeeId)
                    .OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(f => new { f.CustomerId, f.Status });
            });

            // 12. CustomerFeedback
            modelBuilder.Entity<CustomerFeedback>(entity =>
            {
                entity.HasKey(cf => cf.FeedbackId);
                entity.Property(cf => cf.FeedbackType).HasMaxLength(100);
                entity.Property(cf => cf.Comments).HasMaxLength(1000);
                entity.Property(cf => cf.IsActive).HasDefaultValue(true);
                entity.HasIndex(cf => new { cf.BranchId, cf.IsActive, cf.CreatedAt });

                entity.HasOne(cf => cf.Customer)
                    .WithMany()
                    .HasForeignKey(cf => cf.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(cf => cf.Booking)
                    .WithMany()
                    .HasForeignKey(cf => cf.BookingId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(cf => cf.Branch)
                    .WithMany()
                    .HasForeignKey(cf => cf.BranchId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // 13. CustomerLoyaltyTransaction
            modelBuilder.Entity<CustomerLoyaltyTransaction>(entity =>
            {
                entity.HasKey(lt => lt.TransactionId);
                entity.Property(lt => lt.TransactionType).HasMaxLength(30).IsRequired();
                entity.Property(lt => lt.RewardTitle).HasMaxLength(200);
                entity.Property(lt => lt.Notes).HasMaxLength(500);
                entity.Property(lt => lt.CreatedByEmail).HasMaxLength(256);

                entity.HasOne(lt => lt.Customer)
                    .WithMany()
                    .HasForeignKey(lt => lt.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(lt => lt.Booking)
                    .WithMany()
                    .HasForeignKey(lt => lt.BookingId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // 19. CustomerCampaign (Premium CRM)
            modelBuilder.Entity<CustomerCampaign>(entity =>
            {
                entity.HasKey(cc => cc.CampaignId);
                entity.Property(cc => cc.Title).HasMaxLength(200).IsRequired();
                entity.Property(cc => cc.TargetSegment).HasMaxLength(100).IsRequired();
                entity.Property(cc => cc.Channel).HasMaxLength(50).IsRequired();
                entity.Property(cc => cc.PromoCode).HasMaxLength(50);
                entity.Property(cc => cc.Status).HasMaxLength(50);
                entity.Property(cc => cc.SentByEmail).HasMaxLength(256);
            });
        }
    }
}
