using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using carwash.domain.entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace carwash.infrastructure.Data
{
    public static class DbSeeder
    {
        public static string? GeneratedSuperAdminTemporaryPassword { get; private set; }

        public static string GenerateStrongTemporaryPassword()
        {
            const string uppers = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string lowers = "abcdefghijkmnopqrstuvwxyz";
            const string digits = "23456789";
            const string specials = "!@#$%^&*()-_=+";

            var chars = new List<char>
            {
                uppers[RandomNumberGenerator.GetInt32(uppers.Length)],
                uppers[RandomNumberGenerator.GetInt32(uppers.Length)],
                lowers[RandomNumberGenerator.GetInt32(lowers.Length)],
                lowers[RandomNumberGenerator.GetInt32(lowers.Length)],
                digits[RandomNumberGenerator.GetInt32(digits.Length)],
                digits[RandomNumberGenerator.GetInt32(digits.Length)],
                specials[RandomNumberGenerator.GetInt32(specials.Length)],
                specials[RandomNumberGenerator.GetInt32(specials.Length)]
            };

            string allChars = uppers + lowers + digits + specials;
            while (chars.Count < 16)
            {
                chars.Add(allChars[RandomNumberGenerator.GetInt32(allChars.Length)]);
            }

            return new string(chars.OrderBy(_ => RandomNumberGenerator.GetInt32(10000)).ToArray());
        }

        public static async Task SeedAsync(
            MasterCrmDbContext context,
            UserManager<IdentityUser>? userManager = null,
            RoleManager<IdentityRole>? roleManager = null,
            Services.ITenantDbContextFactory? tenantFactory = null)
        {
            await context.Database.EnsureCreatedAsync();

            // 0. Seed Required System Roles
            string[] requiredRoles = { "SuperAdmin", "TenantAdmin", "Admin", "Manager", "Staff" };
            if (roleManager != null)
            {
                foreach (var role in requiredRoles)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole(role));
                    }
                }
            }

            if (userManager != null)
            {
                // A. Initial Super Admin Account: superadmin@carwashcrm.com
                var superAdminEmail = "superadmin@carwashcrm.com";
                var superAdmin = await userManager.FindByEmailAsync(superAdminEmail);
                var appDataDir = Path.Combine(AppContext.BaseDirectory, "App_Data");
                Directory.CreateDirectory(appDataDir);
                var credsPath = Path.Combine(appDataDir, "superadmin_initial_credentials.json");

                if (superAdmin == null)
                {
                    var tempPassword = GenerateStrongTemporaryPassword();
                    GeneratedSuperAdminTemporaryPassword = tempPassword;

                    superAdmin = new IdentityUser
                    {
                        UserName = superAdminEmail,
                        Email = superAdminEmail,
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(superAdmin, tempPassword);
                    await userManager.AddToRoleAsync(superAdmin, "SuperAdmin");
                    await userManager.AddClaimAsync(superAdmin, new Claim("MustChangePassword", "true"));

                    var credsPayload = JsonSerializer.Serialize(new
                    {
                        email = superAdminEmail,
                        temporaryPassword = tempPassword,
                        generatedAtUtc = DateTime.UtcNow,
                        mustChangePassword = true
                    }, new JsonSerializerOptions { WriteIndented = true });
                    await File.WriteAllTextAsync(credsPath, credsPayload);
                }
                else
                {
                    if (File.Exists(credsPath))
                    {
                        try
                        {
                            var json = await File.ReadAllTextAsync(credsPath);
                            using var doc = JsonDocument.Parse(json);
                            if (doc.RootElement.TryGetProperty("temporaryPassword", out var tpProp))
                            {
                                GeneratedSuperAdminTemporaryPassword = tpProp.GetString();
                            }
                        }
                        catch { }
                    }

                    if (string.IsNullOrEmpty(GeneratedSuperAdminTemporaryPassword))
                    {
                        var tempPassword = GenerateStrongTemporaryPassword();
                        GeneratedSuperAdminTemporaryPassword = tempPassword;
                        var token = await userManager.GeneratePasswordResetTokenAsync(superAdmin);
                        await userManager.ResetPasswordAsync(superAdmin, token, tempPassword);

                        var claims = await userManager.GetClaimsAsync(superAdmin);
                        var existingClaims = claims.Where(c => c.Type == "MustChangePassword").ToList();
                        foreach (var ec in existingClaims)
                        {
                            await userManager.RemoveClaimAsync(superAdmin, ec);
                        }
                        await userManager.AddClaimAsync(superAdmin, new Claim("MustChangePassword", "true"));

                        var credsPayload = JsonSerializer.Serialize(new
                        {
                            email = superAdminEmail,
                            temporaryPassword = tempPassword,
                            generatedAtUtc = DateTime.UtcNow,
                            mustChangePassword = true
                        }, new JsonSerializerOptions { WriteIndented = true });
                        await File.WriteAllTextAsync(credsPath, credsPayload);
                    }

                    if (!await userManager.IsInRoleAsync(superAdmin, "SuperAdmin"))
                    {
                        await userManager.AddToRoleAsync(superAdmin, "SuperAdmin");
                    }
                }

                // B. Preserved System Admin: admin@carwash.com
                var legacyAdmin = await userManager.FindByEmailAsync("admin@carwash.com");
                if (legacyAdmin == null)
                {
                    legacyAdmin = new IdentityUser
                    {
                        UserName = "admin@carwash.com",
                        Email = "admin@carwash.com",
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(legacyAdmin, "SuperAdmin123!");
                    await userManager.AddToRoleAsync(legacyAdmin, "SuperAdmin");
                }
                else
                {
                    legacyAdmin.LockoutEnd = null;
                    legacyAdmin.AccessFailedCount = 0;
                    await userManager.UpdateAsync(legacyAdmin);
                    if (!await userManager.IsInRoleAsync(legacyAdmin, "SuperAdmin"))
                    {
                        await userManager.AddToRoleAsync(legacyAdmin, "SuperAdmin");
                    }
                }

                // C. Seed Automatic Role Detection Test Accounts
                // Tenant Admin
                var tenantAdmin = await userManager.FindByEmailAsync("admin@carwashcrm.com");
                if (tenantAdmin == null)
                {
                    tenantAdmin = new IdentityUser
                    {
                        UserName = "admin@carwashcrm.com",
                        Email = "admin@carwashcrm.com",
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(tenantAdmin, "TenantAdmin123!");
                    await userManager.AddToRoleAsync(tenantAdmin, "TenantAdmin");
                    await userManager.AddToRoleAsync(tenantAdmin, "Admin");
                }

                // Manager
                var managerUser = await userManager.FindByEmailAsync("manager@carwashcrm.com");
                if (managerUser == null)
                {
                    managerUser = new IdentityUser
                    {
                        UserName = "manager@carwashcrm.com",
                        Email = "manager@carwashcrm.com",
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(managerUser, "Manager123!");
                    await userManager.AddToRoleAsync(managerUser, "Manager");
                }

                // Staff
                var staffUser = await userManager.FindByEmailAsync("staff@carwashcrm.com");
                if (staffUser == null)
                {
                    staffUser = new IdentityUser
                    {
                        UserName = "staff@carwashcrm.com",
                        Email = "staff@carwashcrm.com",
                        EmailConfirmed = true
                    };
                    await userManager.CreateAsync(staffUser, "Staff123!");
                    await userManager.AddToRoleAsync(staffUser, "Staff");
                }
            }

            // 1. Seed Subscription Plans (1. BASIC: ₱1,500/mo, 2. PLATINUM: ₱3,000/mo, 3. GOLD: ₱5,000/mo)
            var existingBasic = await context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "BASIC");
            if (existingBasic == null)
            {
                context.SubscriptionPlans.Add(new SubscriptionPlan
                {
                    Name = "Basic Plan",
                    Code = "BASIC",
                    Description = "Essential carwash operations for micro companies. Single branch operation.",
                    PriceMonthly = 1500.00m,
                    PriceYearly = 15000.00m,
                    MaxBranches = 1,
                    AllowsBranchManagement = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingBasic.PriceMonthly = 1500.00m;
                existingBasic.PriceYearly = 15000.00m;
                existingBasic.MaxBranches = 1;
            }

            var existingPlat = await context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "PLATINUM");
            if (existingPlat == null)
            {
                context.SubscriptionPlans.Add(new SubscriptionPlan
                {
                    Name = "Platinum Plan",
                    Code = "PLATINUM",
                    Description = "Platinum CRM & Business Intelligence suite with Manage Leads, Activities & Follow-ups, Promotion Offers, Customer Referrals, KPI Dashboard, Six Significant Graphs, BI Reports, BI Actions, and Customer Retentions.",
                    PriceMonthly = 3000.00m,
                    PriceYearly = 30000.00m,
                    MaxBranches = 1,
                    AllowsBranchManagement = false,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingPlat.Name = "Platinum Plan";
                existingPlat.Description = "Platinum CRM & Business Intelligence suite with Manage Leads, Activities & Follow-ups, Promotion Offers, Customer Referrals, KPI Dashboard, Six Significant Graphs, BI Reports, BI Actions, and Customer Retentions.";
                existingPlat.PriceMonthly = 3000.00m;
                existingPlat.PriceYearly = 30000.00m;
                existingPlat.MaxBranches = 1;
            }

            var existingGold = await context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "GOLD");
            if (existingGold == null)
            {
                context.SubscriptionPlans.Add(new SubscriptionPlan
                {
                    Name = "Gold Multi-Branch Plan",
                    Code = "GOLD",
                    Description = "Enterprise multi-site platform supporting up to 3 operational branches (Matina, Buhangin, Agdao).",
                    PriceMonthly = 5000.00m,
                    PriceYearly = 50000.00m,
                    MaxBranches = 3,
                    AllowsBranchManagement = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingGold.PriceMonthly = 5000.00m;
                existingGold.PriceYearly = 50000.00m;
                existingGold.MaxBranches = 3;
                existingGold.AllowsBranchManagement = true;
            }
            await context.SaveChangesAsync();
            await EnsureEntitlementTableAndDefaultsAsync(context);

            var basicPlan = await context.SubscriptionPlans.FirstAsync(p => p.Code == "BASIC");
            var platPlan = await context.SubscriptionPlans.FirstAsync(p => p.Code == "PLATINUM");
            var goldPlan = await context.SubscriptionPlans.FirstAsync(p => p.Code == "GOLD");

            // 2. Seed Default Platform Settings
            if (!await context.PlatformSettings.AnyAsync())
            {
                context.PlatformSettings.AddRange(
                    new PlatformSetting
                    {
                        Key = "Smtp:Host",
                        Value = "smtp.example.com",
                        Category = "Smtp",
                        Description = "SMTP server hostname",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Smtp:Port",
                        Value = "587",
                        Category = "Smtp",
                        Description = "SMTP server port (e.g. 587 for TLS)",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Smtp:SenderEmail",
                        Value = "billing@carwashcrm.com",
                        Category = "Smtp",
                        Description = "Sender email address for reminders",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Smtp:SenderName",
                        Value = "Carwash CRM Super Admin",
                        Category = "Smtp",
                        Description = "Display name for outbound billing emails",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Reminder:DaysBeforeDue",
                        Value = "3",
                        Category = "Reminders",
                        Description = "Days before due date to send upcoming reminder",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Reminder:AutoRemindersEnabled",
                        Value = "true",
                        Category = "Reminders",
                        Description = "Enable or disable automatic email reminder background service",
                        LastUpdatedUtc = DateTime.UtcNow
                    },
                    new PlatformSetting
                    {
                        Key = "Backup:AutoBackupIntervalHours",
                        Value = "24",
                        Category = "Backup",
                        Description = "Interval in hours for scheduled database backups",
                        LastUpdatedUtc = DateTime.UtcNow
                    }
                );
                await context.SaveChangesAsync();
            }

            // 3. Seed Default Terms and Conditions
            if (!await context.TermsAndConditions.AnyAsync())
            {
                context.TermsAndConditions.Add(new TermsAndConditions
                {
                    Title = "Carwash CRM Master Services Agreement",
                    Version = "1.0",
                    Status = "Published",
                    Content = "Welcome to Carwash CRM. By subscribing to or utilizing this multi-tenant platform, tenant companies agree to abide by all data privacy, operational standards, subscription payment obligations, and branch capacity limitations corresponding to their assigned subscription plan.",
                    EffectiveDate = DateTime.UtcNow,
                    PublishedDate = DateTime.UtcNow,
                    CreatedByUserId = "System",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }

            // 4. Retain Tenant 1, Tenant 2, and Tenant 3 (Clean up any stray test companies)
            var otherCompanies = await context.Companies
                .Where(c => c.CompanyCode != "TENANT-001" && c.CompanyCode != "MICRO01" && c.CompanyCode != "TENANT-002" && c.CompanyCode != "TENANT-003")
                .ToListAsync();

            foreach (var c in otherCompanies)
            {
                var devices = await context.Devices.Where(d => d.CompanyId == c.CompanyId).ToListAsync();
                context.Devices.RemoveRange(devices);
                var payments = await context.SubscriptionPayments.Where(p => p.CompanyId == c.CompanyId).ToListAsync();
                context.SubscriptionPayments.RemoveRange(payments);
                var subs = await context.TenantSubscriptions.Where(s => s.CompanyId == c.CompanyId).ToListAsync();
                context.TenantSubscriptions.RemoveRange(subs);
                var dbs = await context.CompanyDatabases.Where(d => d.CompanyId == c.CompanyId).ToListAsync();
                context.CompanyDatabases.RemoveRange(dbs);
                var logs = await context.EmailNotificationLogs.Where(l => l.CompanyId == c.CompanyId).ToListAsync();
                context.EmailNotificationLogs.RemoveRange(logs);
                context.Companies.Remove(c);
            }
            await context.SaveChangesAsync();

            // Seed or standardize Tenant 1
            var tenant1 = await context.Companies.FirstOrDefaultAsync(c => c.CompanyCode == "TENANT-001" || c.CompanyCode == "MICRO01");
            if (tenant1 == null)
            {
                tenant1 = new Company
                {
                    CompanyCode = "TENANT-001",
                    CompanyName = "Tenant 1",
                    CompanyType = "Micro Company",
                    BusinessEmail = "admin@carwashcrm.com",
                    ContactNumber = "+63 917 111 2233",
                    BusinessAddress = "Poblacion, Davao City",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                context.Companies.Add(tenant1);
                await context.SaveChangesAsync();
            }
            else
            {
                tenant1.CompanyCode = "TENANT-001";
                tenant1.CompanyName = "Tenant 1";
                tenant1.CompanyType = "Micro Company";
                tenant1.BusinessEmail = "admin@carwashcrm.com";
                tenant1.ContactNumber = "+63 917 111 2233";
                tenant1.BusinessAddress = "Poblacion, Davao City";
                tenant1.IsActive = true;
                await context.SaveChangesAsync();
            }

            // Ensure Tenant 1 Database record points to db81477
            var db1 = await context.CompanyDatabases.FirstOrDefaultAsync(d => d.CompanyId == tenant1.CompanyId);
            if (db1 == null)
            {
                context.CompanyDatabases.Add(new CompanyDatabase
                {
                    CompanyId = tenant1.CompanyId,
                    ServerName = "db81477.public.databaseasp.net,1433",
                    DatabaseName = "db81477",
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }
            else
            {
                db1.DatabaseName = "db81477";
                await context.SaveChangesAsync();
            }

            // Ensure Tenant 1 has Active Basic subscription
            var sub1 = await context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.CompanyId == tenant1.CompanyId)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            if (sub1 == null)
            {
                sub1 = new TenantSubscription
                {
                    CompanyId = tenant1.CompanyId,
                    SubscriptionPlanId = basicPlan.Id,
                    BillingPeriod = "Monthly",
                    Amount = basicPlan.PriceMonthly,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddMonths(1),
                    NextBillingDate = DateTime.UtcNow.AddMonths(1),
                    Status = "Active",
                    PaymentStatus = "Paid",
                    CreatedAt = DateTime.UtcNow
                };
                context.TenantSubscriptions.Add(sub1);
                await context.SaveChangesAsync();

                context.SubscriptionPayments.Add(new SubscriptionPayment
                {
                    TenantSubscriptionId = sub1.Id,
                    CompanyId = tenant1.CompanyId,
                    Amount = basicPlan.PriceMonthly,
                    DueDate = DateTime.UtcNow.AddDays(7),
                    PaymentDate = DateTime.UtcNow,
                    PaymentStatus = "Paid",
                    PaymentMethod = "Bank Transfer",
                    PaymentReference = "PAY-TENANT-001",
                    RecordedByUserId = "System",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }
            else
            {
                sub1.SubscriptionPlanId = basicPlan.Id;
                sub1.Status = "Active";
                sub1.PaymentStatus = "Paid";
                if (sub1.EndDate < DateTime.UtcNow)
                {
                    sub1.EndDate = DateTime.UtcNow.AddMonths(1);
                    sub1.NextBillingDate = sub1.EndDate;
                }
                await context.SaveChangesAsync();
            }

            // Seed or standardize Tenant 2 (Platinum Plan -> db82087)
            var tenant2 = await context.Companies.FirstOrDefaultAsync(c => c.CompanyCode == "TENANT-002");
            if (tenant2 == null)
            {
                tenant2 = new Company
                {
                    CompanyCode = "TENANT-002",
                    CompanyName = "Tenant 2",
                    CompanyType = "Platinum Company",
                    BusinessEmail = "admin@tenant2carwash.com",
                    ContactNumber = "+63 917 222 8899",
                    BusinessAddress = "J.P. Laurel Ave., Bajada, Davao City",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                context.Companies.Add(tenant2);
                await context.SaveChangesAsync();
            }
            else
            {
                tenant2.CompanyCode = "TENANT-002";
                tenant2.CompanyName = "Tenant 2";
                tenant2.CompanyType = "Platinum Company";
                tenant2.BusinessEmail = "admin@tenant2carwash.com";
                tenant2.ContactNumber = "+63 917 222 8899";
                tenant2.BusinessAddress = "J.P. Laurel Ave., Bajada, Davao City";
                tenant2.IsActive = true;
                await context.SaveChangesAsync();
            }

            // Ensure Tenant 2 Database record points to db82087
            var db2 = await context.CompanyDatabases.FirstOrDefaultAsync(d => d.CompanyId == tenant2.CompanyId);
            if (db2 == null)
            {
                context.CompanyDatabases.Add(new CompanyDatabase
                {
                    CompanyId = tenant2.CompanyId,
                    ServerName = "db82087.public.databaseasp.net,1433",
                    DatabaseName = "db82087",
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }
            else
            {
                db2.ServerName = "db82087.public.databaseasp.net,1433";
                db2.DatabaseName = "db82087";
                db2.IsActive = true;
                await context.SaveChangesAsync();
            }

            // Ensure Tenant 2 has Active Premium subscription (using platPlan / PLATINUM)
            var sub2 = await context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.CompanyId == tenant2.CompanyId)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            if (sub2 == null)
            {
                sub2 = new TenantSubscription
                {
                    CompanyId = tenant2.CompanyId,
                    SubscriptionPlanId = platPlan.Id,
                    BillingPeriod = "Monthly",
                    Amount = platPlan.PriceMonthly,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddMonths(1),
                    NextBillingDate = DateTime.UtcNow.AddMonths(1),
                    Status = "Active",
                    PaymentStatus = "Paid",
                    CreatedAt = DateTime.UtcNow
                };
                context.TenantSubscriptions.Add(sub2);
                await context.SaveChangesAsync();

                context.SubscriptionPayments.Add(new SubscriptionPayment
                {
                    TenantSubscriptionId = sub2.Id,
                    CompanyId = tenant2.CompanyId,
                    Amount = platPlan.PriceMonthly,
                    DueDate = DateTime.UtcNow.AddDays(7),
                    PaymentDate = DateTime.UtcNow,
                    PaymentStatus = "Paid",
                    PaymentMethod = "Bank Transfer",
                    PaymentReference = "PAY-TENANT-002",
                    RecordedByUserId = "System",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }
            else
            {
                sub2.SubscriptionPlanId = platPlan.Id;
                sub2.Amount = platPlan.PriceMonthly;
                sub2.Status = "Active";
                sub2.PaymentStatus = "Paid";
                if (sub2.EndDate < DateTime.UtcNow)
                {
                    sub2.EndDate = DateTime.UtcNow.AddMonths(1);
                    sub2.NextBillingDate = sub2.EndDate;
                }
                await context.SaveChangesAsync();
            }

            // Seed or standardize Tenant 3 (Gold Multi-Branch Plan -> 3 Branches -> db86994)
            var tenant3 = await context.Companies.FirstOrDefaultAsync(c => c.CompanyCode == "TENANT-003");
            if (tenant3 == null)
            {
                tenant3 = new Company
                {
                    CompanyCode = "TENANT-003",
                    CompanyName = "Tenant 3",
                    CompanyType = "Gold Multi-Branch Company",
                    BusinessEmail = "admin@tenant3carwash.com",
                    ContactNumber = "+63 917 333 9900",
                    BusinessAddress = "Matina, Buhangin & Agdao, Davao City",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                context.Companies.Add(tenant3);
                await context.SaveChangesAsync();
            }
            else
            {
                tenant3.CompanyCode = "TENANT-003";
                tenant3.CompanyName = "Tenant 3";
                tenant3.CompanyType = "Gold Multi-Branch Company";
                tenant3.BusinessEmail = "admin@tenant3carwash.com";
                tenant3.ContactNumber = "+63 917 333 9900";
                tenant3.BusinessAddress = "Matina, Buhangin & Agdao, Davao City";
                tenant3.IsActive = true;
                await context.SaveChangesAsync();
            }

            var db3 = await context.CompanyDatabases.FirstOrDefaultAsync(d => d.CompanyId == tenant3.CompanyId);
            if (db3 == null)
            {
                context.CompanyDatabases.Add(new CompanyDatabase
                {
                    CompanyId = tenant3.CompanyId,
                    ServerName = "db86994.public.databaseasp.net,1433",
                    DatabaseName = "db86994",
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }
            else
            {
                db3.ServerName = "db86994.public.databaseasp.net,1433";
                db3.DatabaseName = "db86994";
                db3.IsActive = true;
                await context.SaveChangesAsync();
            }

            var sub3 = await context.TenantSubscriptions
                .Include(s => s.SubscriptionPlan)
                .Where(s => s.CompanyId == tenant3.CompanyId)
                .OrderByDescending(s => s.CreatedAt)
                .FirstOrDefaultAsync();

            if (sub3 == null)
            {
                sub3 = new TenantSubscription
                {
                    CompanyId = tenant3.CompanyId,
                    SubscriptionPlanId = goldPlan.Id,
                    BillingPeriod = "Monthly",
                    Amount = goldPlan.PriceMonthly,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddMonths(1),
                    NextBillingDate = DateTime.UtcNow.AddMonths(1),
                    Status = "Active",
                    PaymentStatus = "Paid",
                    CreatedAt = DateTime.UtcNow
                };
                context.TenantSubscriptions.Add(sub3);
                await context.SaveChangesAsync();

                context.SubscriptionPayments.Add(new SubscriptionPayment
                {
                    TenantSubscriptionId = sub3.Id,
                    CompanyId = tenant3.CompanyId,
                    Amount = goldPlan.PriceMonthly,
                    DueDate = DateTime.UtcNow.AddDays(7),
                    PaymentDate = DateTime.UtcNow,
                    PaymentStatus = "Paid",
                    PaymentMethod = "Bank Transfer",
                    PaymentReference = "PAY-TENANT-003",
                    RecordedByUserId = "System",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }
            else
            {
                sub3.SubscriptionPlanId = goldPlan.Id;
                sub3.Amount = goldPlan.PriceMonthly;
                sub3.Status = "Active";
                sub3.PaymentStatus = "Paid";
                if (sub3.EndDate < DateTime.UtcNow)
                {
                    sub3.EndDate = DateTime.UtcNow.AddMonths(1);
                    sub3.NextBillingDate = sub3.EndDate;
                }
                await context.SaveChangesAsync();
            }

            // 4b. Seed/Sync Tenant 1, Tenant 2, and Tenant 3 Role Accounts with exact claims
            if (userManager != null)
            {
                async Task EnsureTenantUserAsync(string email, string defaultPassword, string[] roles, Company comp, string? branchName = null)
                {
                    var u = await userManager.FindByEmailAsync(email);
                    if (u == null)
                    {
                        u = new IdentityUser
                        {
                            UserName = email,
                            Email = email,
                            EmailConfirmed = true
                        };
                        await userManager.CreateAsync(u, defaultPassword);
                    }
                    else
                    {
                        u.LockoutEnd = null;
                        u.AccessFailedCount = 0;
                        await userManager.UpdateAsync(u);
                    }

                    foreach (var r in roles)
                    {
                        if (!await userManager.IsInRoleAsync(u, r))
                        {
                            await userManager.AddToRoleAsync(u, r);
                        }
                    }

                    var claims = await userManager.GetClaimsAsync(u);
                    var targetClaims = new List<(string Type, string Value)>
                    {
                        ("CompanyId", comp.CompanyId.ToString()),
                        ("CompanyCode", comp.CompanyCode),
                        ("CompanyName", comp.CompanyName)
                    };
                    if (!string.IsNullOrWhiteSpace(branchName))
                    {
                        targetClaims.Add(("BranchName", branchName));
                    }
                    foreach (var (cType, cVal) in targetClaims)
                    {
                        var existing = claims.Where(c => c.Type == cType).ToList();
                        if (existing.Count == 1 && existing[0].Value == cVal) continue;
                        if (existing.Count > 0) await userManager.RemoveClaimsAsync(u, existing);
                        await userManager.AddClaimAsync(u, new Claim(cType, cVal));
                    }
                }

                // Tenant 1 accounts (ensure claims match tenant1.CompanyId / TENANT-001)
                await EnsureTenantUserAsync("admin@carwashcrm.com", "TenantAdmin123!", new[] { "TenantAdmin", "Admin" }, tenant1);
                await EnsureTenantUserAsync("manager@carwashcrm.com", "Manager123!", new[] { "Manager" }, tenant1);
                await EnsureTenantUserAsync("staff@carwashcrm.com", "Staff123!", new[] { "Staff" }, tenant1);

                // Tenant 2 accounts (Platinum Plan -> db82087)
                await EnsureTenantUserAsync("admin@tenant2carwash.com", "Tenant2Admin123!", new[] { "TenantAdmin", "Admin" }, tenant2);
                await EnsureTenantUserAsync("manager@tenant2carwash.com", "Tenant2Manager123!", new[] { "Manager" }, tenant2);
                await EnsureTenantUserAsync("staff@tenant2carwash.com", "Tenant2Staff123!", new[] { "Staff" }, tenant2);

                // Tenant 3 accounts (Gold Multi-Branch Plan: 1 Admin + 3 Branches x [1 Manager, 1 Staff] = 7 accounts)
                await EnsureTenantUserAsync("admin@tenant3carwash.com", "Tenant3Admin123!", new[] { "TenantAdmin", "Admin" }, tenant3, "All Branches");
                await EnsureTenantUserAsync("manager.matina@tenant3carwash.com", "Tenant3Mgr1!", new[] { "Manager" }, tenant3, "Matina Main Branch");
                await EnsureTenantUserAsync("staff.matina@tenant3carwash.com", "Tenant3Staff1!", new[] { "Staff" }, tenant3, "Matina Main Branch");
                await EnsureTenantUserAsync("manager.buhangin@tenant3carwash.com", "Tenant3Mgr2!", new[] { "Manager" }, tenant3, "Buhangin Express Branch");
                await EnsureTenantUserAsync("staff.buhangin@tenant3carwash.com", "Tenant3Staff2!", new[] { "Staff" }, tenant3, "Buhangin Express Branch");
                await EnsureTenantUserAsync("manager.agdao@tenant3carwash.com", "Tenant3Mgr3!", new[] { "Manager" }, tenant3, "Agdao Detailing Hub");
                await EnsureTenantUserAsync("staff.agdao@tenant3carwash.com", "Tenant3Staff3!", new[] { "Staff" }, tenant3, "Agdao Detailing Hub");
            }

            // 5. Seed Tenant Operational Records via TenantFactory if available
            if (tenantFactory != null)
            {
                // Seed Tenant 1 Operational Data
                try
                {
                    using var t1Db = await tenantFactory.CreateDbContextAsync(tenant1.CompanyId);

                    if (!await t1Db.Customers.AnyAsync())
                    {
                        t1Db.Customers.Add(new Customer
                        {
                            // TenantId removed – tenant context is set by factory
                            CustomerCode = "CUST-M01",
                            CustomerName = "Juan Dela Cruz",
                            ContactNumber = "+63 912 345 6789",
                            EmailAddress = "juan@example.com",
                            Address = "Poblacion, Davao City",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        });
                        t1Db.Services.Add(new Service
                        {
                            // TenantId removed
                            ServiceCode = "SRV-M01",
                            ServiceName = "Basic Quick Wash",
                            Description = "Exterior rinse, foam soap, and hand dry",
                            Price = 150.00m,
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        });
                        t1Db.Employees.Add(new Employee
                        {
                            // TenantId removed
                            EmployeeCode = "EMP-M01",
                            EmployeeName = "Ramon Bautista",
                            ContactNumber = "+63 920 111 2233",
                            Position = "Washer",
                            IsActive = true,
                            CreatedAt = DateTime.UtcNow
                        });
                        await t1Db.SaveChangesAsync();
                    }
                }
                catch
                {
                    // Tenant database schema already ready
                }

                // Seed Tenant 3 (3 Branches + 1 Manager & 1 Staff per branch)
                try
                {
                    using var t3Db = await tenantFactory.CreateDbContextAsync(tenant3.CompanyId);
                    await t3Db.Database.EnsureCreatedAsync();

                    if (!await t3Db.Branches.AnyAsync())
                    {
                        t3Db.Branches.AddRange(
                            new Branch { BranchName = "Matina Main Branch", BranchAddress = "McArthur Hwy, Matina, Davao City", IsActive = true, CreatedAt = DateTime.UtcNow },
                            new Branch { BranchName = "Buhangin Express Branch", BranchAddress = "Km 5 Buhangin Rd, Davao City", IsActive = true, CreatedAt = DateTime.UtcNow },
                            new Branch { BranchName = "Agdao Detailing Hub", BranchAddress = "Lapu-Lapu St, Agdao, Davao City", IsActive = true, CreatedAt = DateTime.UtcNow }
                        );
                        await t3Db.SaveChangesAsync();
                    }

                    // Ensure Tenant 3 bookings are evenly distributed across all 3 branches
                    var t3Branches = await t3Db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).Select(b => b.BranchId).ToListAsync();
                    if (t3Branches.Count > 0)
                    {
                        var unbranched = await t3Db.Bookings.Where(b => b.BranchId == null).ToListAsync();
                        if (unbranched.Count > 0)
                        {
                            for (int i = 0; i < unbranched.Count; i++)
                            {
                                unbranched[i].BranchId = t3Branches[i % t3Branches.Count];
                            }
                            await t3Db.SaveChangesAsync();
                        }
                    }

                    if (await t3Db.Services.CountAsync() < 4)
                    {
                        var existingCodes = new HashSet<string>(await t3Db.Services.Select(s => s.ServiceCode).ToListAsync(), StringComparer.OrdinalIgnoreCase);
                        var defaultServices = new[]
                        {
                            new Service { ServiceCode = "SRV-T301", ServiceName = "Express Foam Wash", Description = "High-pressure rinse, snow foam wash, tire black & hand dry", Price = 220m, DurationMinutes = 30, IsActive = true },
                            new Service { ServiceCode = "SRV-T302", ServiceName = "Premium Hydro-Wax Wash", Description = "Exterior foam wash + SiO2 spray sealant & interior vacuum", Price = 420m, DurationMinutes = 45, IsActive = true },
                            new Service { ServiceCode = "SRV-T303", ServiceName = "Full Interior Detailing", Description = "Deep carpet shampoo, leather conditioning & ozone deodorizer", Price = 1450m, DurationMinutes = 90, IsActive = true },
                            new Service { ServiceCode = "SRV-T304", ServiceName = "SUV Ceramic Maintenance", Description = "pH-neutral wash + ceramic topper booster for coated SUVs", Price = 980m, DurationMinutes = 60, IsActive = true },
                            new Service { ServiceCode = "SRV-T305", ServiceName = "Cabin Steam & Sanitize", Description = "Anti-bacterial steam treatment for vents, seats & headliner", Price = 680m, DurationMinutes = 45, IsActive = true },
                            new Service { ServiceCode = "SRV-T306", ServiceName = "Glass Acid Rain Removal", Description = "Watermark buffing & hydrophobic windshield coating", Price = 850m, DurationMinutes = 60, IsActive = true }
                        };
                        foreach (var svc in defaultServices)
                        {
                            if (!existingCodes.Contains(svc.ServiceCode)) t3Db.Services.Add(svc);
                        }
                        await t3Db.SaveChangesAsync();
                    }

                    // Ensure realistic mix of customers with email and walk-in customers without email
                    var t3WalkIns = await t3Db.Customers.OrderBy(c => c.CustomerId).Take(15).ToListAsync();
                    if (t3WalkIns.Count > 0 && t3WalkIns.All(c => !string.IsNullOrWhiteSpace(c.EmailAddress)))
                    {
                        for (int i = 0; i < Math.Min(10, t3WalkIns.Count); i++)
                        {
                            t3WalkIns[i].EmailAddress = string.Empty;
                        }
                        await t3Db.SaveChangesAsync();
                    }

                    if (!await t3Db.Employees.AnyAsync())
                    {
                        t3Db.Employees.AddRange(
                            new Employee { EmployeeCode = "EMP-T301", EmployeeName = "Marco Reyes (Matina Mgr)", Position = "Branch Manager / Supervisor", ContactNumber = "09173011011", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-8) },
                            new Employee { EmployeeCode = "EMP-T302", EmployeeName = "Carlo Dizon (Matina Staff)", Position = "Carwash Specialist", ContactNumber = "09173011012", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-6) },
                            new Employee { EmployeeCode = "EMP-T303", EmployeeName = "Rhea Santos (Buhangin Mgr)", Position = "Branch Manager / Supervisor", ContactNumber = "09173011021", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-7) },
                            new Employee { EmployeeCode = "EMP-T304", EmployeeName = "Jomar Cruz (Buhangin Staff)", Position = "Senior Detailer", ContactNumber = "09173011022", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-5) },
                            new Employee { EmployeeCode = "EMP-T305", EmployeeName = "Liza Bautista (Agdao Mgr)", Position = "Branch Manager / Supervisor", ContactNumber = "09173011031", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-6) },
                            new Employee { EmployeeCode = "EMP-T306", EmployeeName = "Kevin Lim (Agdao Staff)", Position = "Interior Detailing Specialist", ContactNumber = "09173011032", IsActive = true, CreatedAt = DateTime.UtcNow.AddMonths(-4) }
                        );
                        await t3Db.SaveChangesAsync();
                    }
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"[DbSeeder] Tenant 3 branch/employee seed skipped: {ex.Message}");
                }

                // Sanitize any legacy CP1252-encoded Philippine Peso mojibake ('â‚±' -> '₱') in tenant DBs
                await SanitizeTenantPesoMojibakeAsync(tenantFactory, tenant1.CompanyId);
                await SanitizeTenantPesoMojibakeAsync(tenantFactory, tenant2.CompanyId);
                await SanitizeTenantPesoMojibakeAsync(tenantFactory, tenant3.CompanyId);

                // Ensure realistic transactions in every main CRM module for Tenant 1, Tenant 2, and Tenant 3
                await SeedMinimumCrmTransactionsAsync(tenantFactory, tenant1.CompanyId, isPlatinum: false);
                await SeedMinimumCrmTransactionsAsync(tenantFactory, tenant2.CompanyId, isPlatinum: true);
                await SeedMinimumCrmTransactionsAsync(tenantFactory, tenant3.CompanyId, isPlatinum: true);
            }
        }

        private static async Task SeedMinimumCrmTransactionsAsync(Services.ITenantDbContextFactory tenantFactory, int companyId, bool isPlatinum)
        {
            const int minTx = 105;
            const int minCust = 105;
            const int minPromos = 105;
            const int minBookings = 205;
            const int minLeads = 205;
            try
            {
                using var db = await tenantFactory.CreateDbContextAsync(companyId);
                await db.Database.EnsureCreatedAsync();

                const string schemaSql = @"
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Services' AND COLUMN_NAME = 'DurationMinutes')
    ALTER TABLE Services ADD DurationMinutes INT NOT NULL DEFAULT 30;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'DurationMinutes')
    ALTER TABLE Bookings ADD DurationMinutes INT NOT NULL DEFAULT 30;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'ScheduledEndTime')
    ALTER TABLE Bookings ADD ScheduledEndTime DATETIME2 NULL;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'AppliedPromotionId')
    ALTER TABLE Bookings ADD AppliedPromotionId INT NULL;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'AppliedPromoCode')
    ALTER TABLE Bookings ADD AppliedPromoCode NVARCHAR(50) NULL;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'DiscountAmount')
    ALTER TABLE Bookings ADD DiscountAmount DECIMAL(18,2) NOT NULL DEFAULT 0;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'PromoRedemptionStatus')
    ALTER TABLE Bookings ADD PromoRedemptionStatus NVARCHAR(30) NULL;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'RedeemedReferralId')
    ALTER TABLE Bookings ADD RedeemedReferralId INT NULL;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'RedeemedLoyaltyPoints')
    ALTER TABLE Bookings ADD RedeemedLoyaltyPoints INT NOT NULL DEFAULT 0;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerFeedbacks')
BEGIN
    CREATE TABLE CustomerFeedbacks (
        FeedbackId INT IDENTITY(1,1) PRIMARY KEY,
        BookingId INT NULL,
        CustomerId INT NOT NULL,
        FeedbackType NVARCHAR(100) NOT NULL DEFAULT 'General / Overall Experience',
        Rating INT NOT NULL DEFAULT 5,
        Comments NVARCHAR(MAX) NULL,
        FeedbackDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerFeedbacks' AND COLUMN_NAME = 'FeedbackType')
    ALTER TABLE CustomerFeedbacks ADD FeedbackType NVARCHAR(100) NOT NULL DEFAULT 'General / Overall Experience';
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FollowUps')
BEGIN
    CREATE TABLE FollowUps (
        FollowUpId INT IDENTITY(1,1) PRIMARY KEY,
        Subject NVARCHAR(250) NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        CustomerId INT NULL,
        AssignedEmployeeId INT NULL,
        ScheduledDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        Status NVARCHAR(50) NOT NULL DEFAULT 'Scheduled',
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Promotions')
BEGIN
    CREATE TABLE Promotions (
        PromotionId INT IDENTITY(1,1) PRIMARY KEY,
        PromoCode NVARCHAR(50) NOT NULL,
        Title NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        DiscountType NVARCHAR(50) NOT NULL DEFAULT 'Percentage',
        DiscountValue DECIMAL(18,2) NOT NULL DEFAULT 0,
        StartDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        EndDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        MinInactiveDays INT NOT NULL DEFAULT 0,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerLoyaltyTransactions')
BEGIN
    CREATE TABLE CustomerLoyaltyTransactions (
        TransactionId INT IDENTITY(1,1) PRIMARY KEY,
        CustomerId INT NOT NULL,
        PointsDelta INT NOT NULL,
        TransactionType NVARCHAR(30) NOT NULL,
        RewardTitle NVARCHAR(200) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedByEmail NVARCHAR(256) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;";
                await db.Database.ExecuteSqlRawAsync(schemaSql);

                var rng = new Random(companyId * 7919 + 101);
                var nowUtc = DateTime.UtcNow;
                var shopOffset = TimeSpan.FromHours(8);
                var todayLocal = nowUtc.Add(shopOffset).Date;

                // Ensure at least 105 realistic active customers
                var activeCustomers = await db.Customers.Where(c => c.IsActive).OrderBy(c => c.CustomerId).ToListAsync();
                var usedCustCodes = new HashSet<string>(await db.Customers.Select(c => c.CustomerCode).ToListAsync(), StringComparer.OrdinalIgnoreCase);

                string[] firstNames = { "Mateo", "Gabriel", "Rafael", "Daniel", "Nathaniel", "Paolo", "Marco", "Lorenzo", "Christian", "Andrei", "Camille", "Sofia", "Bea", "Angelica", "Clarisse", "Denise", "Bianca", "Patricia", "Katrina", "Isabela", "Miguel", "Carlo", "Joshua", "Kevin", "Bryan", "Tricia", "Nicole", "Samantha", "Aljon", "Francis", "Jericho", "Vince", "Mikaela", "Hannah", "Renz", "Anton" };
                string[] lastNames = { "Reyes", "Santos", "Mendoza", "Bautista", "Garcia", "Aquino", "Torres", "Ramos", "Navarro", "Castillo", "Villanueva", "Soriano", "Del Rosario", "Fernandez", "Cruz", "Alcantara", "Flores", "Salazar", "Valdez", "Ocampo", "Aguilar", "Pangilinan", "Vergara", "Diaz" };
                string[] vehicles = { "Toyota Vios Silver", "Honda City White", "Mitsubishi Mirage Red", "Toyota Fortuner Black", "Honda Civic Gray", "Suzuki Ertiga Blue", "Ford Ranger Orange", "Nissan Almera White", "Toyota Innova Brown", "Hyundai Accent Silver", "Mazda 3 White", "Kia Seltos Black" };
                string[] prefixes = { "0917", "0918", "0919", "0920", "0927", "0928", "0939", "0945", "0956", "0966", "0977", "0995" };
                string[] platePrefixes = { "DAV", "NGA", "KCL", "LAC", "MAA", "CBE", "ZAM", "CAG" };

                if (activeCustomers.Count < minCust)
                {
                    int custSeq = 1;
                    int needed = minCust - activeCustomers.Count;
                    var newCusts = new List<Customer>(needed);
                    for (int i = 0; i < needed; i++)
                    {
                        string code;
                        do { code = $"CUST-{custSeq++:D3}"; } while (usedCustCodes.Contains(code));
                        usedCustCodes.Add(code);

                        string fName = firstNames[rng.Next(firstNames.Length)];
                        string lName = lastNames[rng.Next(lastNames.Length)];
                        string fullName = $"{fName} {lName}";
                        string phone = $"{prefixes[rng.Next(prefixes.Length)]}-{rng.Next(100, 999)}-{rng.Next(1000, 9999)}";
                        string plate = $"{platePrefixes[rng.Next(platePrefixes.Length)]}-{rng.Next(1000, 9999)}";
                        string veh = $"{plate} ({vehicles[rng.Next(vehicles.Length)]})";
                        string email = $"{fName.ToLowerInvariant()}.{lName.ToLowerInvariant().Replace(" ", "")}{custSeq}@example.com";

                        newCusts.Add(new Customer
                        {
                            CustomerCode = code,
                            CustomerName = fullName,
                            ContactNumber = phone,
                            EmailAddress = email,
                            Address = veh,
                            IsActive = true,
                            CreatedAt = nowUtc.AddDays(-rng.Next(45, 195))
                        });
                    }
                    db.Customers.AddRange(newCusts);
                    await db.SaveChangesAsync();
                    activeCustomers = await db.Customers.Where(c => c.IsActive).OrderBy(c => c.CustomerId).ToListAsync();
                }

                // Fallback active service/employee if DB somehow lacks one
                var activeServices = await db.Services.Where(s => s.IsActive).OrderBy(s => s.ServiceId).ToListAsync();
                if (activeServices.Count == 0)
                {
                    db.Services.Add(new Service { ServiceCode = "SVC-001", ServiceName = "Express Body Wash", Description = "Exterior foam wash and hand dry", Price = 200m, DurationMinutes = 30, IsActive = true, CreatedAt = nowUtc });
                    await db.SaveChangesAsync();
                    activeServices = await db.Services.Where(s => s.IsActive).OrderBy(s => s.ServiceId).ToListAsync();
                }

                var activeEmployees = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.EmployeeId).ToListAsync();
                if (activeEmployees.Count == 0)
                {
                    db.Employees.Add(new Employee { EmployeeCode = "EMP-001", EmployeeName = "Ramon Bautista", ContactNumber = "0917-555-0101", Position = "Carwash Specialist", IsActive = true, CreatedAt = nowUtc });
                    await db.SaveChangesAsync();
                    activeEmployees = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.EmployeeId).ToListAsync();
                }

                // ----------------------------------------------------------
                // 0. PLATINUM: PROMOTIONS (>= 105; keep active promos tidy <= 12)
                // ----------------------------------------------------------
                if (isPlatinum)
                {
                    int existingPromoCount = await db.Promotions.CountAsync();
                    if (existingPromoCount < minPromos)
                    {
                        int toCreate = minPromos - existingPromoCount;
                        var usedPromoCodes = new HashSet<string>(await db.Promotions.Select(p => p.PromoCode).ToListAsync(), StringComparer.OrdinalIgnoreCase);
                        int activePromoCount = await db.Promotions.CountAsync(p => p.IsActive);
                        int promoSeq = existingPromoCount + 1;

                        string[] seasonThemes = { "Rainy Season Shield", "Weekend Foam Special", "Payday Shine Deal", "SUV Interior Refresh", "VIP Comeback Treat", "Midweek Express Saver", "Summer Wax Boost", "Holiday Flash Wash", "Monday Early Bird", "Loyalty Appreciation Offer" };
                        string[] discTypes = { "Percentage", "FixedAmount", "Freebie" };
                        int[] minDaysOpts = { 0, 0, 15, 30, 60 };

                        var newPromos = new List<Promotion>(toCreate);
                        for (int i = 0; i < toCreate; i++)
                        {
                            string pCode;
                            do { pCode = $"PROMO-{promoSeq++:D3}"; } while (usedPromoCodes.Contains(pCode));
                            usedPromoCodes.Add(pCode);

                            string theme = seasonThemes[i % seasonThemes.Length];
                            string dType = discTypes[i % discTypes.Length];
                            decimal dVal = dType == "Percentage"
                                ? new[] { 10m, 15m, 20m, 25m }[rng.Next(4)]
                                : (dType == "FixedAmount" ? new[] { 50m, 75m, 100m, 150m }[rng.Next(4)] : 0m);
                            int minInactive = minDaysOpts[rng.Next(minDaysOpts.Length)];

                            bool makeActive = activePromoCount < 12;
                            if (makeActive) activePromoCount++;

                            DateTime pStart = makeActive ? nowUtc.AddDays(-15) : nowUtc.AddDays(-rng.Next(40, 340));
                            DateTime pEnd = makeActive ? nowUtc.AddDays(45) : pStart.AddDays(rng.Next(14, 30));

                            string desc = dType == "Freebie"
                                ? $"{theme} — complimentary interior vacuum or tire black add-on"
                                : (dType == "Percentage" ? $"{theme} — {dVal:N0}% discount on wash packages" : $"{theme} — ₱{dVal:N0} OFF wash total");

                            newPromos.Add(new Promotion
                            {
                                PromoCode = pCode,
                                Title = $"{theme} #{promoSeq - 1}",
                                Description = desc,
                                DiscountType = dType,
                                DiscountValue = dVal,
                                StartDate = pStart,
                                EndDate = pEnd,
                                MinInactiveDays = minInactive,
                                IsActive = makeActive,
                                CreatedAt = pStart
                            });
                        }
                        db.Promotions.AddRange(newPromos);
                        await db.SaveChangesAsync();
                    }
                }

                var activePromos = isPlatinum
                    ? await db.Promotions.Where(p => p.IsActive).OrderBy(p => p.PromotionId).ToListAsync()
                    : new List<Promotion>();

                // ----------------------------------------------------------
                // 1. BOOKINGS + BOOKING SERVICES + PAYMENTS (>= 205)
                // ----------------------------------------------------------
                int existingBookingCount = await db.Bookings.CountAsync();
                if (existingBookingCount < minBookings)
                {
                    int toCreate = minBookings - existingBookingCount;
                    var usedBookingCodes = new HashSet<string>(await db.Bookings.Select(b => b.BookingCode).ToListAsync(), StringComparer.OrdinalIgnoreCase);
                    int bkSeq = existingBookingCount + 1;

                    DateTime todayStartUtc = DateTime.SpecifyKind(todayLocal.Subtract(shopOffset), DateTimeKind.Utc);
                    DateTime todayEndUtc = todayStartUtc.AddDays(1);
                    int todayExistingBookings = await db.Bookings.CountAsync(b =>
                        b.BookingStatus != "Cancelled" && b.BookingDate >= todayStartUtc && b.BookingDate < todayEndUtc);
                    int todaySlotsToAdd = Math.Max(0, 2 - todayExistingBookings);

                    string[] sources = { "Walk-in (Direct Bay Arrival)", "Phone Call", "Facebook Messenger / Post", "Instagram DM", "Customer Referral", "Website / Online Form" };
                    string[] payMethods = { "Cash", "GCash", "Maya", "Bank Transfer" };

                    // Track per-employee daily slots to prevent overlapping assignments
                    var occupiedByEmp = new HashSet<string>();
                    var createdPairs = new List<(Booking Booking, Service Service, string PayMethod, string PayStatus)>(toCreate);

                    for (int i = 0; i < toCreate; i++)
                    {
                        var cust = activeCustomers[i % activeCustomers.Count];
                        var svc = activeServices[rng.Next(activeServices.Count)];
                        int dur = svc.DurationMinutes > 0 ? svc.DurationMinutes : 30;
                        int slotsCount = Math.Max(1, (dur + 14) / 15);

                        int daysAgo;
                        bool isToday = false;
                        if (i < todaySlotsToAdd)
                        {
                            daysAgo = 0;
                            isToday = true;
                        }
                        else if (i < todaySlotsToAdd + 3)
                        {
                            daysAgo = 1;
                        }
                        else if (i < (int)(toCreate * 0.44))
                        {
                            daysAgo = rng.Next(2, 28);
                        }
                        else
                        {
                            daysAgo = rng.Next(31, 175);
                        }

                        var emp = activeEmployees[i % activeEmployees.Count];
                        DateTime dateLocal = todayLocal.AddDays(-daysAgo);
                        int startSlotIdx = isToday
                            ? (i == 0 ? 4 : 10) // 9:00 AM / 10:30 AM on different employees
                            : rng.Next(0, 32);  // 8:00 AM - 4:00 PM in 15-min steps

                        // Advance slot if colliding on same employee & day
                        int safety = 0;
                        while (safety < 34)
                        {
                            bool clash = false;
                            for (int k = 0; k < slotsCount; k++)
                            {
                                if (occupiedByEmp.Contains($"{emp.EmployeeId}:{dateLocal:yyyyMMdd}:{startSlotIdx + k}"))
                                {
                                    clash = true;
                                    break;
                                }
                            }
                            if (!clash) break;
                            startSlotIdx = (startSlotIdx + 2) % 34;
                            if (safety == 33) emp = activeEmployees[(i + 1) % activeEmployees.Count];
                            safety++;
                        }
                        for (int k = 0; k < slotsCount; k++)
                            occupiedByEmp.Add($"{emp.EmployeeId}:{dateLocal:yyyyMMdd}:{startSlotIdx + k}");

                        DateTime startLocal = dateLocal.AddHours(8).AddMinutes(startSlotIdx * 15);
                        DateTime startUtc = DateTime.SpecifyKind(startLocal.Subtract(shopOffset), DateTimeKind.Utc);
                        DateTime endUtc = startUtc.AddMinutes(dur);

                        string status;
                        string payStatus;
                        if (isToday)
                        {
                            status = i == 0 ? "In Progress" : "In Queue";
                            payStatus = "Unpaid";
                        }
                        else
                        {
                            int roll = rng.Next(100);
                            if (roll < 84) { status = "Completed"; payStatus = "Paid"; }
                            else if (roll < 91) { status = "Completed"; payStatus = "Unpaid"; }
                            else if (roll < 95) { status = "In Queue"; payStatus = "Unpaid"; }
                            else { status = "Cancelled"; payStatus = "Unpaid"; }
                        }

                        Promotion? promo = null;
                        decimal discAmt = 0m;
                        decimal finalTotal = svc.Price;
                        string? promoRedemptionStatus = null;
                        if (activePromos.Count > 0 && rng.Next(100) < 18)
                        {
                            promo = activePromos[rng.Next(activePromos.Count)];
                            if (string.Equals(promo.DiscountType, "Percentage", StringComparison.OrdinalIgnoreCase))
                                discAmt = Math.Round(svc.Price * (promo.DiscountValue / 100m), 2);
                            else if (string.Equals(promo.DiscountType, "FixedAmount", StringComparison.OrdinalIgnoreCase) || string.Equals(promo.DiscountType, "Fixed", StringComparison.OrdinalIgnoreCase))
                                discAmt = Math.Min(svc.Price, promo.DiscountValue);
                            finalTotal = Math.Max(0m, svc.Price - discAmt);
                            promoRedemptionStatus = status == "Cancelled"
                                ? "Voided"
                                : (status == "Completed" && payStatus == "Paid" ? "Redeemed" : "Applied");
                        }

                        string bCode;
                        do { bCode = $"BK-{startLocal:yyyyMM}-{bkSeq++:D3}"; } while (usedBookingCodes.Contains(bCode));
                        usedBookingCodes.Add(bCode);

                        string src = sources[rng.Next(sources.Length)];
                        string notes = $"[Source: {src}]";
                        if (promo != null)
                        {
                            notes += promo.DiscountType == "Freebie"
                                ? $" [Promo: {promo.PromoCode} | Freebie: {promo.Title}]"
                                : $" [Promo: {promo.PromoCode} | Discount: ₱{discAmt:N2}]";
                        }

                        var booking = new Booking
                        {
                            BookingCode = bCode,
                            CustomerId = cust.CustomerId,
                            ServiceId = svc.ServiceId,
                            EmployeeId = emp.EmployeeId,
                            BookingDate = startUtc,
                            DurationMinutes = dur,
                            ScheduledEndTime = endUtc,
                            StartTime = (status == "In Progress" || status == "Completed") ? startUtc : null,
                            EndTime = status == "Completed" ? endUtc : null,
                            BookingStatus = status,
                            TotalAmount = finalTotal,
                            AppliedPromotionId = promo?.PromotionId,
                            AppliedPromoCode = promo?.PromoCode,
                            DiscountAmount = discAmt,
                            PromoRedemptionStatus = promoRedemptionStatus,
                            Notes = notes,
                            CreatedAt = startUtc.AddHours(-2)
                        };

                        string method = payMethods[rng.Next(payMethods.Length)];
                        createdPairs.Add((booking, svc, method, payStatus));
                    }

                    db.Bookings.AddRange(createdPairs.Select(x => x.Booking));
                    await db.SaveChangesAsync();

                    var bookingServices = new List<BookingService>(createdPairs.Count);
                    var payments = new List<Payment>(createdPairs.Count);
                    int payRefStart = await db.Payments.CountAsync() + 1;
                    for (int i = 0; i < createdPairs.Count; i++)
                    {
                        var (bk, svc, method, payStatus) = createdPairs[i];
                        bookingServices.Add(new BookingService
                        {
                            BookingId = bk.BookingId,
                            ServiceId = svc.ServiceId,
                            UnitPrice = svc.Price,
                            Quantity = 1,
                            Subtotal = svc.Price
                        });
                        payments.Add(new Payment
                        {
                            BookingId = bk.BookingId,
                            Amount = bk.TotalAmount,
                            PaymentMethod = method,
                            PaymentStatus = payStatus,
                            PaymentDate = bk.BookingDate.AddMinutes(bk.DurationMinutes),
                            ReferenceNumber = $"REF-{(payRefStart + i):D4}"
                        });
                    }
                    db.BookingServices.AddRange(bookingServices);
                    db.Payments.AddRange(payments);
                    await db.SaveChangesAsync();
                }

                // ----------------------------------------------------------
                // 2. CUSTOMER FEEDBACKS (>= 105)
                // ----------------------------------------------------------
                int existingFbCount = await db.CustomerFeedbacks.CountAsync();
                if (existingFbCount < minTx)
                {
                    int toCreate = minTx - existingFbCount;
                    var completedBookings = await db.Bookings
                        .AsNoTracking()
                        .Where(b => b.BookingStatus == "Completed")
                        .OrderByDescending(b => b.BookingDate)
                        .Take(160)
                        .Select(b => new { b.BookingId, b.CustomerId, b.BookingDate })
                        .ToListAsync();

                    string[] posComments = { "Very clean finish and fast bay turnaround.", "Staff was polite and thorough with interior vacuuming.", "Paint looks glossy after wax, great service!", "Worth every peso, smooth booking experience.", "Detailer checked every corner before handoff." };
                    string[] midComments = { "Wash quality is good, waiting area was a bit busy.", "Decent job overall, took slightly longer than expected." };
                    string[] lowComments = { "Missed water spots near the side mirrors.", "Long queue wait and dashboard needed another wipe." };
                    string[] fbTypes = { "Service Quality", "Staff Courtesy", "Speed & Turnaround", "Interior Detailing", "General / Overall Experience" };

                    var newFbs = new List<CustomerFeedback>(toCreate);
                    for (int i = 0; i < toCreate; i++)
                    {
                        int ratingRoll = rng.Next(100);
                        int rating = ratingRoll < 62 ? 5 : (ratingRoll < 88 ? 4 : (ratingRoll < 95 ? 3 : (ratingRoll < 98 ? 2 : 1)));
                        string fbType = rating <= 2 ? "Complaint" : fbTypes[rng.Next(fbTypes.Length)];
                        string comment = rating >= 4
                            ? posComments[rng.Next(posComments.Length)]
                            : (rating == 3 ? midComments[rng.Next(midComments.Length)] : lowComments[rng.Next(lowComments.Length)]);

                        int? bkId = completedBookings.Count > 0 ? completedBookings[i % completedBookings.Count].BookingId : null;
                        int cid = completedBookings.Count > 0
                            ? completedBookings[i % completedBookings.Count].CustomerId
                            : activeCustomers[i % activeCustomers.Count].CustomerId;
                        DateTime fbDate = completedBookings.Count > 0
                            ? completedBookings[i % completedBookings.Count].BookingDate.AddHours(2)
                            : nowUtc.AddDays(-rng.Next(2, 170));

                        newFbs.Add(new CustomerFeedback
                        {
                            BookingId = bkId,
                            CustomerId = cid,
                            FeedbackType = fbType,
                            Rating = rating,
                            Comments = comment,
                            FeedbackDate = fbDate,
                            CreatedAt = fbDate
                        });
                    }
                    db.CustomerFeedbacks.AddRange(newFbs);
                    await db.SaveChangesAsync();
                }

                if (!isPlatinum) return;

                // ----------------------------------------------------------
                // 3. PLATINUM: LEADS (>= 205)
                // ----------------------------------------------------------
                int existingLeadCount = await db.Leads.CountAsync();
                if (existingLeadCount < minLeads)
                {
                    int toCreate = minLeads - existingLeadCount;
                    var usedLeadCodes = new HashSet<string>(await db.Leads.Select(l => l.LeadCode).ToListAsync(), StringComparer.OrdinalIgnoreCase);
                    int leadSeq = existingLeadCount + 1;
                    string[] leadSources = { "Facebook Messenger", "Phone Call", "Walk-in", "Instagram DM", "Website", "Customer Referral" };

                    var newLeads = new List<Lead>(toCreate);
                    for (int i = 0; i < toCreate; i++)
                    {
                        string lCode;
                        do { lCode = $"LEAD-{leadSeq++:D3}"; } while (usedLeadCodes.Contains(lCode));
                        usedLeadCodes.Add(lCode);

                        string fName = firstNames[rng.Next(firstNames.Length)];
                        string lName = lastNames[rng.Next(lastNames.Length)];
                        int roll = rng.Next(100);
                        string status = roll < 45 ? "Converted" : (roll < 58 ? "Booked" : (roll < 73 ? "Interested" : (roll < 89 ? "Contacted" : "New")));
                        var emp = activeEmployees[rng.Next(activeEmployees.Count)];
                        int? convertedCustId = status == "Converted" ? activeCustomers[rng.Next(activeCustomers.Count)].CustomerId : null;
                        DateTime created = nowUtc.AddDays(-rng.Next(1, 175));

                        newLeads.Add(new Lead
                        {
                            LeadCode = lCode,
                            CustomerName = $"{fName} {lName}",
                            ContactNumber = $"{prefixes[rng.Next(prefixes.Length)]}-{rng.Next(100, 999)}-{rng.Next(1000, 9999)}",
                            EmailAddress = $"{fName.ToLowerInvariant()}.{lName.ToLowerInvariant().Replace(" ", "")}.lead{leadSeq}@example.com",
                            VehicleModel = vehicles[rng.Next(vehicles.Length)],
                            EstimatedValue = new[] { 250m, 450m, 650m, 950m, 1500m, 2200m }[rng.Next(6)],
                            LeadSource = leadSources[rng.Next(leadSources.Length)],
                            Status = status,
                            Notes = $"Interested in full wash & detailing package ({status})",
                            AssignedEmployeeId = emp.EmployeeId,
                            ConvertedCustomerId = convertedCustId,
                            CreatedAt = created,
                            UpdatedAt = created.AddHours(4)
                        });
                    }
                    db.Leads.AddRange(newLeads);
                    await db.SaveChangesAsync();
                }

                // ----------------------------------------------------------
                // 4. PLATINUM: FOLLOW-UPS (>= 105)
                // ----------------------------------------------------------
                int existingFuCount = await db.FollowUps.CountAsync();
                if (existingFuCount < minTx)
                {
                    int toCreate = minTx - existingFuCount;
                    var newFUs = new List<FollowUp>(toCreate);
                    for (int i = 0; i < toCreate; i++)
                    {
                        var cust = activeCustomers[i % activeCustomers.Count];
                        var emp = activeEmployees[i % activeEmployees.Count];
                        bool isHistorical = i < (int)(toCreate * 0.88);
                        DateTime dt = isHistorical ? nowUtc.AddDays(-rng.Next(5, 170)) : nowUtc.AddDays(-rng.Next(0, 3));
                        int daysAway = rng.Next(16, 65);
                        string rec = activePromos.Count > 0
                            ? $"Offer active promo '{activePromos[0].Title}' ({activePromos[0].PromoCode})"
                            : "Offer routine maintenance wash & wax";

                        newFUs.Add(new FollowUp
                        {
                            CustomerId = cust.CustomerId,
                            AssignedEmployeeId = emp.EmployeeId,
                            Subject = daysAway >= 30
                                ? $"Inactive / At-Risk Win-Back: {cust.CustomerName} ({daysAway} days)"
                                : $"Routine Wash Reminder: {cust.CustomerName} ({daysAway} days)",
                            Notes = $"Customer last visited {daysAway} days ago. Recommendation: {rec}",
                            ScheduledDate = dt,
                            Status = isHistorical ? "Completed" : (rng.Next(2) == 0 ? "Pending" : "Scheduled"),
                            CreatedAt = dt
                        });
                    }
                    db.FollowUps.AddRange(newFUs);
                    await db.SaveChangesAsync();
                }

                // ----------------------------------------------------------
                // 5. PLATINUM: ACTIVITIES (>= 105)
                // ----------------------------------------------------------
                int existingActCount = await db.Activities.CountAsync();
                if (existingActCount < minTx)
                {
                    int toCreate = minTx - existingActCount;
                    string[] actTypes = { "Call", "SMS", "Wash Update", "Service Reminder", "Inspection" };
                    var newActs = new List<Activity>(toCreate);
                    for (int i = 0; i < toCreate; i++)
                    {
                        var cust = activeCustomers[i % activeCustomers.Count];
                        var emp = activeEmployees[i % activeEmployees.Count];
                        string actType = actTypes[rng.Next(actTypes.Length)];
                        bool done = i < (int)(toCreate * 0.88);
                        DateTime dt = done ? nowUtc.AddDays(-rng.Next(2, 170)) : nowUtc.AddDays(rng.Next(0, 3));

                        newActs.Add(new Activity
                        {
                            ActivityType = actType,
                            Subject = $"{actType}: {cust.CustomerName}",
                            Description = $"{actType} outreach and bay coordination for {cust.Address}",
                            CustomerId = cust.CustomerId,
                            AssignedEmployeeId = emp.EmployeeId,
                            Status = done ? "Completed" : "Pending",
                            DueDate = dt,
                            CreatedAt = dt
                        });
                    }
                    db.Activities.AddRange(newActs);
                    await db.SaveChangesAsync();
                }

                // ----------------------------------------------------------
                // 6. PLATINUM: LOYALTY TRANSACTIONS (sync all Paid washes + >= 105)
                // ----------------------------------------------------------
                int existingLoyaltyCount = await db.CustomerLoyaltyTransactions.CountAsync();
                {
                    var qualifyingPaid = await db.Bookings
                        .Include(b => b.Payments)
                        .AsNoTracking()
                        .Where(b => b.BookingStatus == "Completed" && b.Payments.Any(p => p.PaymentStatus == "Paid"))
                        .OrderBy(b => b.BookingDate)
                        .ToListAsync();

                    var existingTitles = new HashSet<string>(
                        await db.CustomerLoyaltyTransactions
                            .Where(t => t.RewardTitle != null)
                            .Select(t => t.RewardTitle!)
                            .ToListAsync(),
                        StringComparer.OrdinalIgnoreCase);

                    var toInsertTxs = new List<CustomerLoyaltyTransaction>();
                    var earnedCountsByCust = new Dictionary<int, int>();

                    foreach (var bk in qualifyingPaid)
                    {
                        int earnedPts = bk.TotalAmount >= 1100m ? 5 : (bk.TotalAmount >= 700m ? 4 : (bk.TotalAmount >= 400m ? 3 : 2));
                        earnedCountsByCust[bk.CustomerId] = earnedCountsByCust.GetValueOrDefault(bk.CustomerId) + earnedPts;
                        string title = $"Completed Wash ({bk.BookingCode})";
                        if (existingTitles.Contains(title)) continue;
                        existingTitles.Add(title);

                        toInsertTxs.Add(new CustomerLoyaltyTransaction
                        {
                            CustomerId = bk.CustomerId,
                            PointsDelta = earnedPts,
                            TransactionType = "Earn",
                            RewardTitle = title,
                            Notes = $"Auto-earned +{earnedPts} loyalty pts (₱{bk.TotalAmount:N2} service) on verified paid wash {bk.BookingCode}",
                            CreatedByEmail = "system@tenant2carwash.com",
                            CreatedAt = bk.BookingDate.AddMinutes(bk.DurationMinutes)
                        });
                    }

                    // Ensure total loyalty ledger rows >= 105 with realistic Bonus/Redeem entries (strictly keeping balance >= 0)
                    int currentTotal = existingLoyaltyCount + toInsertTxs.Count;
                    if (currentTotal < minTx)
                    {
                        int extraNeeded = minTx - currentTotal;
                        var remainingPts = earnedCountsByCust.ToDictionary(kv => kv.Key, kv => kv.Value);
                        for (int i = 0; i < extraNeeded; i++)
                        {
                            var candidateId = remainingPts.Where(kv => kv.Value >= 20).Select(kv => kv.Key).FirstOrDefault();
                            if (candidateId > 0 && (i % 2 == 1))
                            {
                                remainingPts[candidateId] -= 20;
                                toInsertTxs.Add(new CustomerLoyaltyTransaction
                                {
                                    CustomerId = candidateId,
                                    PointsDelta = -20,
                                    TransactionType = "Redeem",
                                    RewardTitle = $"Booking Discount (PERK-{i + 1:D3})",
                                    Notes = "Redeemed 20 pts (-₱50.00) at wash counter",
                                    CreatedByEmail = "manager@tenant2carwash.com",
                                    CreatedAt = nowUtc.AddDays(-rng.Next(5, 140))
                                });
                            }
                            else
                            {
                                int cid = activeCustomers[i % activeCustomers.Count].CustomerId;
                                remainingPts[cid] = remainingPts.GetValueOrDefault(cid) + 20;
                                toInsertTxs.Add(new CustomerLoyaltyTransaction
                                {
                                    CustomerId = cid,
                                    PointsDelta = 20,
                                    TransactionType = "Bonus",
                                    RewardTitle = $"Seasonal Loyalty Appreciation Bonus #{i + 1}",
                                    Notes = "Seasonal loyalty bonus points credited",
                                    CreatedByEmail = "admin@tenant2carwash.com",
                                    CreatedAt = nowUtc.AddDays(-rng.Next(35, 160))
                                });
                            }
                        }
                    }

                    if (toInsertTxs.Count > 0)
                    {
                        db.CustomerLoyaltyTransactions.AddRange(toInsertTxs);
                        await db.SaveChangesAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[DbSeeder] SeedMinimumCrmTransactionsAsync failed for companyId={companyId}: {ex.Message}");
                // Preserve resilience if tenant database is unreachable during offline startup
            }
        }

        private static async Task SanitizeTenantPesoMojibakeAsync(Services.ITenantDbContextFactory tenantFactory, int companyId)
        {
            const string sanitizeSql = @"
DECLARE @bad NVARCHAR(10) = NCHAR(226) + NCHAR(8218) + NCHAR(177);
DECLARE @good NVARCHAR(2) = NCHAR(8369);

IF OBJECT_ID('Promotions', 'U') IS NOT NULL AND EXISTS (SELECT 1 FROM Promotions WHERE Title LIKE '%' + @bad + '%' OR Description LIKE '%' + @bad + '%')
    UPDATE Promotions SET Title = REPLACE(Title, @bad, @good), Description = REPLACE(Description, @bad, @good) WHERE Title LIKE '%' + @bad + '%' OR Description LIKE '%' + @bad + '%';

IF OBJECT_ID('FollowUps', 'U') IS NOT NULL AND EXISTS (SELECT 1 FROM FollowUps WHERE Subject LIKE '%' + @bad + '%' OR Notes LIKE '%' + @bad + '%')
    UPDATE FollowUps SET Subject = REPLACE(Subject, @bad, @good), Notes = REPLACE(Notes, @bad, @good) WHERE Subject LIKE '%' + @bad + '%' OR Notes LIKE '%' + @bad + '%';

IF OBJECT_ID('CustomerReferrals', 'U') IS NOT NULL AND EXISTS (SELECT 1 FROM CustomerReferrals WHERE RewardDescription LIKE '%' + @bad + '%')
    UPDATE CustomerReferrals SET RewardDescription = REPLACE(RewardDescription, @bad, @good) WHERE RewardDescription LIKE '%' + @bad + '%';

IF OBJECT_ID('CustomerLoyaltyTransactions', 'U') IS NOT NULL AND EXISTS (SELECT 1 FROM CustomerLoyaltyTransactions WHERE RewardTitle LIKE '%' + @bad + '%' OR Notes LIKE '%' + @bad + '%')
    UPDATE CustomerLoyaltyTransactions SET RewardTitle = REPLACE(RewardTitle, @bad, @good), Notes = REPLACE(Notes, @bad, @good) WHERE RewardTitle LIKE '%' + @bad + '%' OR Notes LIKE '%' + @bad + '%';

IF OBJECT_ID('Services', 'U') IS NOT NULL AND EXISTS (SELECT 1 FROM Services WHERE ServiceName LIKE '%' + @bad + '%' OR Description LIKE '%' + @bad + '%')
    UPDATE Services SET ServiceName = REPLACE(ServiceName, @bad, @good), Description = REPLACE(Description, @bad, @good) WHERE ServiceName LIKE '%' + @bad + '%' OR Description LIKE '%' + @bad + '%';";

            try
            {
                using var db = await tenantFactory.CreateDbContextAsync(companyId);
                await db.Database.ExecuteSqlRawAsync(sanitizeSql);
            }
            catch
            {
                // Ignore if tenant DB is unreachable or schema differs
            }
        }

        public static async Task EnsureEntitlementTableAndDefaultsAsync(MasterCrmDbContext context)
        {
            const string createSql = @"
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SubscriptionPlanEntitlements')
BEGIN
    CREATE TABLE SubscriptionPlanEntitlements (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        SubscriptionPlanId INT NOT NULL,
        ModuleKey NVARCHAR(80) NOT NULL,
        ModuleName NVARCHAR(150) NOT NULL,
        IsEnabled BIT NOT NULL DEFAULT 0,
        UpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_SubscriptionPlanEntitlements_SubscriptionPlans FOREIGN KEY (SubscriptionPlanId) REFERENCES SubscriptionPlans(Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX IX_SubscriptionPlanEntitlements_Plan_Module ON SubscriptionPlanEntitlements(SubscriptionPlanId, ModuleKey);
END;";

            await context.Database.ExecuteSqlRawAsync(createSql);

            var plans = await context.SubscriptionPlans
                .Include(p => p.Entitlements)
                .ToListAsync();

            var definitions = CrmModuleKeys.GetDefaultDefinitions();
            bool changed = false;

            foreach (var plan in plans)
            {
                bool isBasic = plan.Code.Equals("BASIC", StringComparison.OrdinalIgnoreCase);
                bool isGold = plan.Code.Equals("GOLD", StringComparison.OrdinalIgnoreCase);
                bool isPlat = plan.Code.Equals("PLATINUM", StringComparison.OrdinalIgnoreCase)
                    || plan.Code.Equals("PREMIUM", StringComparison.OrdinalIgnoreCase);

                if (isPlat && !plan.Name.Equals("Platinum Plan", StringComparison.OrdinalIgnoreCase))
                {
                    plan.Name = "Platinum Plan";
                    changed = true;
                }

                foreach (var (key, name, basicEnabled, platEnabled, goldEnabled) in definitions)
                {
                    bool targetEnabled = isGold ? goldEnabled : (isPlat ? platEnabled : (isBasic ? basicEnabled : false));
                    var existing = plan.Entitlements.FirstOrDefault(e => e.ModuleKey.Equals(key, StringComparison.OrdinalIgnoreCase));
                    if (existing == null)
                    {
                        context.SubscriptionPlanEntitlements.Add(new SubscriptionPlanEntitlement
                        {
                            SubscriptionPlanId = plan.Id,
                            ModuleKey = key,
                            ModuleName = name,
                            IsEnabled = targetEnabled,
                            UpdatedAt = DateTime.UtcNow
                        });
                        changed = true;
                    }
                    else
                    {
                        if (!existing.ModuleName.Equals(name, StringComparison.Ordinal))
                        {
                            existing.ModuleName = name;
                            existing.UpdatedAt = DateTime.UtcNow;
                            changed = true;
                        }
                        if ((isBasic || isPlat || isGold) && existing.IsEnabled != targetEnabled)
                        {
                            existing.IsEnabled = targetEnabled;
                            existing.UpdatedAt = DateTime.UtcNow;
                            changed = true;
                        }
                    }
                }
            }

            if (changed)
            {
                await context.SaveChangesAsync();
            }
        }
    }
}
