#nullable disable warnings
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using carwash.asp.DTOs.Tenant;

namespace carwash.asp.Controllers;

public abstract class TenantControllerBase : ControllerBase
{
	protected readonly ITenantDbContextFactory _tenantFactory;

	protected readonly MasterCrmDbContext _masterContext;

	protected readonly IAuditService _auditService;

	protected readonly ISubscriptionEntitlementService _entitlements;

	protected readonly UserManager<IdentityUser> _userManager;

	protected const int LoyalMinQualifyingVisits = 5;

	protected const decimal LoyalMinVerifiedSpend = 5000m;

	protected const int InactiveThresholdDays = 30;

	protected const int LoyaltyRedeemUnitPoints = 20;

	protected const decimal LoyaltyRedeemUnitPhp = 50m;

	protected const decimal ReferralRewardDiscountPhp = 50m;

	protected static readonly ConcurrentDictionary<int, bool> _ensuredTenants = new ConcurrentDictionary<int, bool>();

	protected static readonly ConcurrentDictionary<int, SemaphoreSlim> _tenantSchemaLocks = new ConcurrentDictionary<int, SemaphoreSlim>();

	protected const int ShopOpenHour = 8;

	protected const int ShopCloseHour = 18;

	protected const int SlotIntervalMinutes = 15;

	protected static readonly SemaphoreSlim _followUpGenLock = new SemaphoreSlim(1, 1);

	protected bool IsStaffOnly => User.IsInRole("Staff") && !User.IsInRole("Manager") && !User.IsInRole("TenantAdmin") && !User.IsInRole("Admin") && !User.IsInRole("SuperAdmin");

	protected TenantControllerBase(ITenantDbContextFactory tenantFactory, MasterCrmDbContext masterContext, IAuditService auditService, ISubscriptionEntitlementService entitlements, UserManager<IdentityUser> userManager)
	{
		_tenantFactory = tenantFactory;
		_masterContext = masterContext;
		_auditService = auditService;
		_entitlements = entitlements;
		_userManager = userManager;
	}

	protected Task<TenantAccessResult> ValidateAccessAsync(string? requiredModuleKey = null, params string[] allowedRoles)
	{
		return _entitlements.ValidateTenantAccessAsync(User, HttpContext, requiredModuleKey, allowedRoles);
	}

	protected static bool IsQualifyingPaidBooking(Booking b)
	{
		return b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid");
	}

	protected static bool IsOpenFollowUpStatus(string? status)
	{
		int result;
		switch (status)
		{
		default:
			result = ((status == "Returned - Checked In") ? 1 : 0);
			break;
		case "Pending":
		case "Scheduled":
		case "Returned - Booking Made":
			result = 1;
			break;
		}
		return (byte)result != 0;
	}

	protected static string ComputeCustomerLifecycleStage(int qualifyingVisits, decimal verifiedSpend, int daysSinceLastQualifyingVisit, bool hasActiveFollowUp)
	{
		if (qualifyingVisits <= 0)
		{
			return (hasActiveFollowUp && daysSinceLastQualifyingVisit >= 30) ? "Win-Back / Retention" : "New Customer";
		}
		if (daysSinceLastQualifyingVisit >= 30)
		{
			return hasActiveFollowUp ? "Win-Back / Retention" : "Inactive / At-Risk";
		}
		if (qualifyingVisits >= 5 || verifiedSpend >= 5000m)
		{
			return "Loyal Customer";
		}
		if (qualifyingVisits >= 2)
		{
			return "Returning Customer";
		}
		return "First-Time Customer";
	}

	protected static async Task<string> GenerateUniqueCodeAsync(IQueryable<string> existingCodes, string prefix, int padDigits = 3, bool fillGaps = false)
	{
		List<string> codes = await existingCodes.Where((string text) => text.StartsWith(prefix)).ToListAsync();
		if (fillGaps)
		{
			HashSet<int> used = new HashSet<int>();
			foreach (string c in codes)
			{
				if (c.Length > prefix.Length && int.TryParse(c.Substring(prefix.Length), out var n) && n > 0)
				{
					used.Add(n);
				}
			}
			int next;
			for (next = 1; used.Contains(next); next++)
			{
			}
			return prefix + next.ToString($"D{padDigits}");
		}
		int maxNum = 0;
		foreach (string c2 in codes)
		{
			if (c2.Length > prefix.Length && int.TryParse(c2.Substring(prefix.Length), out var n2) && n2 > maxNum)
			{
				maxNum = n2;
			}
		}
		return prefix + (maxNum + 1).ToString($"D{padDigits}");
	}

	protected static async Task EnsureTenantSchemaAsync(TenantCrmDbContext db, int companyId)
	{
		if (_ensuredTenants.ContainsKey(companyId))
		{
			return;
		}
		SemaphoreSlim sem = _tenantSchemaLocks.GetOrAdd(companyId, (int _) => new SemaphoreSlim(1, 1));
		await sem.WaitAsync();
		try
		{
			if (!_ensuredTenants.ContainsKey(companyId))
			{
				string[] ddlStatements = new string[]
				{
					"IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Services' AND COLUMN_NAME = 'DurationMinutes') ALTER TABLE Services ADD DurationMinutes INT NOT NULL DEFAULT 30;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'DurationMinutes') ALTER TABLE Bookings ADD DurationMinutes INT NOT NULL DEFAULT 30;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'ScheduledEndTime') ALTER TABLE Bookings ADD ScheduledEndTime DATETIME2 NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'BranchId') ALTER TABLE Bookings ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Employees' AND COLUMN_NAME = 'BranchId') ALTER TABLE Employees ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerFeedbacks' AND COLUMN_NAME = 'BranchId') ALTER TABLE CustomerFeedbacks ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Customers' AND COLUMN_NAME = 'BranchId') ALTER TABLE Customers ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Leads' AND COLUMN_NAME = 'BranchId') ALTER TABLE Leads ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Activities' AND COLUMN_NAME = 'BranchId') ALTER TABLE Activities ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'FollowUps' AND COLUMN_NAME = 'BranchId') ALTER TABLE FollowUps ADD BranchId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerFeedbacks' AND COLUMN_NAME = 'IsActive') ALTER TABLE CustomerFeedbacks ADD IsActive BIT NOT NULL DEFAULT 1;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerLoyaltyTransactions' AND COLUMN_NAME = 'BookingId') ALTER TABLE CustomerLoyaltyTransactions ADD BookingId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'StartTime') ALTER TABLE Bookings ADD StartTime DATETIME2 NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'EndTime') ALTER TABLE Bookings ADD EndTime DATETIME2 NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'Notes') ALTER TABLE Bookings ADD Notes NVARCHAR(MAX) NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'AppliedPromotionId') ALTER TABLE Bookings ADD AppliedPromotionId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'AppliedPromoCode') ALTER TABLE Bookings ADD AppliedPromoCode NVARCHAR(50) NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'DiscountAmount') ALTER TABLE Bookings ADD DiscountAmount DECIMAL(18,2) NOT NULL DEFAULT 0;",
					"IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'PromoRedemptionStatus') ALTER TABLE Bookings ADD PromoRedemptionStatus NVARCHAR(30) NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'RedeemedReferralId') ALTER TABLE Bookings ADD RedeemedReferralId INT NULL;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Bookings' AND COLUMN_NAME = 'RedeemedLoyaltyPoints') ALTER TABLE Bookings ADD RedeemedLoyaltyPoints INT NOT NULL DEFAULT 0;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerFeedbacks')\n                      BEGIN\n                          CREATE TABLE CustomerFeedbacks (\n                              FeedbackId INT IDENTITY(1,1) PRIMARY KEY,\n                              BookingId INT NULL,\n                              CustomerId INT NOT NULL,\n                              FeedbackType NVARCHAR(100) NOT NULL DEFAULT 'General / Overall Experience',\n                              Rating INT NOT NULL DEFAULT 5,\n                              Comments NVARCHAR(MAX) NULL,\n                              FeedbackDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),\n                              CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()\n                          );\n                      END;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'CustomerFeedbacks' AND COLUMN_NAME = 'FeedbackType') ALTER TABLE CustomerFeedbacks ADD FeedbackType NVARCHAR(100) NOT NULL DEFAULT 'General / Overall Experience';", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FollowUps')\n                      BEGIN\n                          CREATE TABLE FollowUps (\n                              FollowUpId INT IDENTITY(1,1) PRIMARY KEY,\n                              Subject NVARCHAR(250) NOT NULL,\n                              Notes NVARCHAR(MAX) NULL,\n                              CustomerId INT NULL,\n                              AssignedEmployeeId INT NULL,\n                              ScheduledDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),\n                              Status NVARCHAR(50) NOT NULL DEFAULT 'Scheduled',\n                              CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()\n                          );\n                      END;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Promotions')\n                      BEGIN\n                          CREATE TABLE Promotions (\n                              PromotionId INT IDENTITY(1,1) PRIMARY KEY,\n                              PromoCode NVARCHAR(50) NOT NULL,\n                              Title NVARCHAR(200) NOT NULL,\n                              Description NVARCHAR(MAX) NULL,\n                              DiscountType NVARCHAR(50) NOT NULL DEFAULT 'Percentage',\n                              DiscountValue DECIMAL(18,2) NOT NULL DEFAULT 0,\n                              StartDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),\n                              EndDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),\n                              MinInactiveDays INT NOT NULL DEFAULT 0,\n                              IsActive BIT NOT NULL DEFAULT 1,\n                              CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()\n                          );\n                      END;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Promotions' AND COLUMN_NAME = 'MinInactiveDays') ALTER TABLE Promotions ADD MinInactiveDays INT NOT NULL DEFAULT 0;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerLoyaltyTransactions')\n                      BEGIN\n                          CREATE TABLE CustomerLoyaltyTransactions (\n                              TransactionId INT IDENTITY(1,1) PRIMARY KEY,\n                              CustomerId INT NOT NULL,\n                              PointsDelta INT NOT NULL,\n                              TransactionType NVARCHAR(30) NOT NULL,\n                              RewardTitle NVARCHAR(200) NULL,\n                              Notes NVARCHAR(500) NULL,\n                              CreatedByEmail NVARCHAR(256) NULL,\n                              CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()\n                          );\n                      END;", "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerCampaigns')\n                      BEGIN\n                          CREATE TABLE CustomerCampaigns (\n                              CampaignId INT IDENTITY(1,1) PRIMARY KEY,\n                              Title NVARCHAR(200) NOT NULL,\n                              TargetSegment NVARCHAR(100) NOT NULL,\n                              Channel NVARCHAR(50) NOT NULL,\n                              PromoCode NVARCHAR(50) NULL,\n                              MessageBody NVARCHAR(MAX) NOT NULL,\n                              RecipientCount INT NOT NULL DEFAULT 0,\n                              Status NVARCHAR(50) NOT NULL DEFAULT 'Sent',\n                              SentByEmail NVARCHAR(256) NULL,\n                              CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()\n                          );\n                      END;"
				};
				string[] dmlStatements = new string[2] { "IF OBJECT_ID('Payments', 'U') IS NOT NULL UPDATE Payments SET PaymentStatus = 'Unpaid' WHERE PaymentStatus = 'Pending' OR PaymentStatus IS NULL OR PaymentStatus = '';", "IF OBJECT_ID('Bookings', 'U') IS NOT NULL\n                      BEGIN\n                          UPDATE b\n                          SET b.PromoRedemptionStatus = CASE\n                              WHEN b.BookingStatus = 'Cancelled' THEN 'Voided'\n                              WHEN b.BookingStatus = 'Completed' AND EXISTS (SELECT 1 FROM Payments p WHERE p.BookingId = b.BookingId AND p.PaymentStatus = 'Paid') THEN 'Redeemed'\n                              ELSE 'Applied'\n                          END\n                          FROM Bookings b\n                          WHERE (b.PromoRedemptionStatus IS NULL OR b.PromoRedemptionStatus = '')\n                            AND (b.AppliedPromoCode IS NOT NULL OR b.Notes LIKE '%[[]Promo:%');\n                      END;" };
				await ExecuteBatchWithFallbackAsync(ddlStatements);
				await ExecuteBatchWithFallbackAsync(dmlStatements);
				_ensuredTenants[companyId] = true;
			}
		}
		catch
		{
		}
		finally
		{
			sem.Release();
		}
		async Task ExecuteBatchWithFallbackAsync(string[] batch)
		{
			try
			{
				await db.Database.ExecuteSqlRawAsync(string.Join("\n", batch));
			}
			catch
			{
				foreach (string stmt in batch)
				{
					try
					{
						await db.Database.ExecuteSqlRawAsync(stmt);
					}
					catch
					{
					}
				}
			}
		}
	}

	protected static TimeSpan ResolveShopOffset(int? tzOffsetMinutes)
	{
		if (tzOffsetMinutes.HasValue && tzOffsetMinutes.Value >= -720 && tzOffsetMinutes.Value <= 840)
		{
			return TimeSpan.FromMinutes(tzOffsetMinutes.Value);
		}
		return TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
	}

	protected static DateTime ToShopLocal(DateTime dt, TimeSpan offset)
	{
		return DateTime.SpecifyKind(((dt.Kind == DateTimeKind.Utc) ? dt : ((dt.Kind == DateTimeKind.Local) ? dt.ToUniversalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc))).Add(offset), DateTimeKind.Unspecified);
	}

	protected static DateTime FromShopLocalToUtc(DateTime shopLocal, TimeSpan offset)
	{
		return DateTime.SpecifyKind(shopLocal.Subtract(offset), DateTimeKind.Utc);
	}

	protected static int NormalizeDurationMinutes(int rawMinutes, int defaultMinutes = 30, int maxMinutes = 480)
	{
		if (rawMinutes <= 0)
		{
			return defaultMinutes;
		}
		int value = (rawMinutes + 15 - 1) / 15 * 15;
		return Math.Clamp(value, 15, maxMinutes);
	}

	protected static DateTime GetBookingEndUtc(Booking b)
	{
		if (b.ScheduledEndTime.HasValue)
		{
			return b.ScheduledEndTime.Value;
		}
		int num = ((b.DurationMinutes > 0) ? b.DurationMinutes : 30);
		return b.BookingDate.AddMinutes(num);
	}

	protected static bool IntervalsOverlap(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd)
	{
		return aStart < bEnd && bStart < aEnd;
	}

	protected static List<Employee> GetAvailableStaffForInterval(List<Employee> activeStaff, List<Booking> nonCancelledBookings, DateTime intervalStartUtc, DateTime intervalEndUtc, TimeSpan shopOffset, DateTime targetLocalDate, int? excludeBookingId = null)
	{
		if (activeStaff.Count == 0)
		{
			return new List<Employee>();
		}
		int num = 0;
		HashSet<int> busyEmployeeIds = new HashSet<int>();
		Dictionary<int, int> dailyBookingCounts = new Dictionary<int, int>();
		foreach (Booking nonCancelledBooking in nonCancelledBookings)
		{
			if ((excludeBookingId.HasValue && nonCancelledBooking.BookingId == excludeBookingId.Value) || string.Equals(nonCancelledBooking.BookingStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			DateTime dateTime = ((nonCancelledBooking.BookingDate.Kind == DateTimeKind.Utc) ? nonCancelledBooking.BookingDate : DateTime.SpecifyKind(nonCancelledBooking.BookingDate, DateTimeKind.Utc));
			DateTime dateTime2 = GetBookingEndUtc(nonCancelledBooking);
			if (dateTime2.Kind != DateTimeKind.Utc)
			{
				dateTime2 = DateTime.SpecifyKind(dateTime2, DateTimeKind.Utc);
			}
			if (nonCancelledBooking.EmployeeId.HasValue && ToShopLocal(dateTime, shopOffset).Date == targetLocalDate)
			{
				dailyBookingCounts[nonCancelledBooking.EmployeeId.Value] = ((!dailyBookingCounts.TryGetValue(nonCancelledBooking.EmployeeId.Value, out var value)) ? 1 : (value + 1));
			}
			if (IntervalsOverlap(intervalStartUtc, intervalEndUtc, dateTime, dateTime2))
			{
				if (nonCancelledBooking.EmployeeId.HasValue && nonCancelledBooking.EmployeeId.Value > 0)
				{
					busyEmployeeIds.Add(nonCancelledBooking.EmployeeId.Value);
				}
				else
				{
					num++;
				}
			}
		}
		List<Employee> list = (from e in activeStaff
			where !busyEmployeeIds.Contains(e.EmployeeId)
			orderby dailyBookingCounts.TryGetValue(e.EmployeeId, out var value2) ? value2 : 0, e.EmployeeId
			select e).ToList();
		if (num >= list.Count)
		{
			return new List<Employee>();
		}
		if (num > 0)
		{
			list = list.Take(list.Count - num).ToList();
		}
		return list;
	}

	protected static async Task<int> AcquireSqlAppLockAsync(TenantCrmDbContext db, IDbContextTransaction tx, string resource, int timeoutMs = 10000)
	{
		DbConnection conn = db.Database.GetDbConnection();
		if (conn.State != ConnectionState.Open)
		{
			await conn.OpenAsync();
		}
		int result;
		await using (DbCommand cmd = conn.CreateCommand())
		{
			cmd.Transaction = tx.GetDbTransaction();
			cmd.CommandText = "EXEC @res = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;";
			DbParameter pRes = cmd.CreateParameter();
			pRes.ParameterName = "@res";
			pRes.DbType = DbType.Int32;
			pRes.Direction = ParameterDirection.Output;
			cmd.Parameters.Add(pRes);
			DbParameter pResource = cmd.CreateParameter();
			pResource.ParameterName = "@resource";
			pResource.DbType = DbType.String;
			pResource.Size = 255;
			pResource.Value = resource;
			cmd.Parameters.Add(pResource);
			DbParameter pTimeout = cmd.CreateParameter();
			pTimeout.ParameterName = "@timeout";
			pTimeout.DbType = DbType.Int32;
			pTimeout.Value = timeoutMs;
			cmd.Parameters.Add(pTimeout);
			await cmd.ExecuteNonQueryAsync();
			result = ((pRes.Value is int r) ? r : (-999));
		}
		return result;
	}

	protected static string NormalizePhoneDigits(string? phone)
	{
		if (string.IsNullOrWhiteSpace(phone))
		{
			return string.Empty;
		}
		char[] value = phone.Where(char.IsDigit).ToArray();
		return new string(value);
	}


	protected static async Task<int> ComputeCustomerLoyaltyBalanceAsync(TenantCrmDbContext db, int customerId)
	{
		if (customerId <= 0)
		{
			return 0;
		}
		var paidAmounts = await db.Bookings.AsNoTracking().Where((Booking b) => b.CustomerId == customerId && b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid")).Select((Booking b) => b.TotalAmount).ToListAsync(); int washPts = paidAmounts.Sum((decimal amt) => ComputeWashLoyaltyPoints(amt));
		List<CustomerLoyaltyTransaction> txs = await (from t in db.CustomerLoyaltyTransactions.AsNoTracking()
			where t.CustomerId == customerId
			select t).ToListAsync();
		int bonusPts = txs.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Bonus").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta);
		int redeemedPts = Math.Abs(txs.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Redeem").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta));
		int refundedPts = txs.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Refund").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta);
		return Math.Max(0, washPts + bonusPts - Math.Max(0, redeemedPts - refundedPts));
	}

	protected async Task<List<CustomerCrmSnapshot>> BuildCustomerCrmSnapshotsAsync(TenantCrmDbContext db)
	{
		DateTime now = DateTime.UtcNow;
		List<Customer> customers = await (from customer in db.Customers.AsNoTracking()
			where customer.IsActive
			select customer).ToListAsync();
		var qualifyingBookings = await (from b in db.Bookings.Include((Booking b) => b.Payments).AsNoTracking()
			where b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid")
			select new { b.CustomerId, b.TotalAmount, b.BookingDate }).ToListAsync();
		List<CustomerLoyaltyTransaction> loyaltyTxs = await db.CustomerLoyaltyTransactions.AsNoTracking().ToListAsync();
		HashSet<int> activeFollowUpCusts = (await (from f in db.FollowUps.AsNoTracking()
			where f.CustomerId != (int?)null && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")
			select f.CustomerId.Value).Distinct().ToListAsync()).ToHashSet();
		var bookingByCust = (from b in qualifyingBookings
			group b by b.CustomerId).ToDictionary(g => g.Key, g => g.ToList());
		Dictionary<int, List<CustomerLoyaltyTransaction>> txByCust = (from t in loyaltyTxs
			group t by t.CustomerId).ToDictionary((IGrouping<int, CustomerLoyaltyTransaction> g) => g.Key, (IGrouping<int, CustomerLoyaltyTransaction> g) => g.ToList());
		List<CustomerCrmSnapshot> result = new List<CustomerCrmSnapshot>(customers.Count);
		foreach (Customer c in customers)
		{
			bookingByCust.TryGetValue(c.CustomerId, out var cBookings);
			int visits = cBookings?.Count ?? 0;
			decimal totalSpent = cBookings?.Sum(b => b.TotalAmount) ?? 0m;
			DateTime? lastVisit = ((cBookings != null && cBookings.Count > 0) ? new DateTime?(cBookings.Max(b => b.BookingDate)) : ((DateTime?)null));
			int daysInactive = (lastVisit.HasValue ? Math.Max(0, (int)(now - lastVisit.Value).TotalDays) : Math.Max(0, (int)(now - c.CreatedAt).TotalDays));
			string segment = ComputeCustomerLifecycleStage(visits, totalSpent, daysInactive, activeFollowUpCusts.Contains(c.CustomerId));
			int washPts = cBookings?.Sum(b => ComputeWashLoyaltyPoints(b.TotalAmount)) ?? 0;
			txByCust.TryGetValue(c.CustomerId, out var cTxs);
			int bonusPts = cTxs?.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Bonus").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta) ?? 0;
			int redeemedRaw = ((cTxs != null) ? Math.Abs(cTxs.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Redeem").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta)) : 0);
			int refundedPts = cTxs?.Where((CustomerLoyaltyTransaction t) => t.TransactionType == "Refund").Sum((CustomerLoyaltyTransaction t) => t.PointsDelta) ?? 0;
			int redeemedPts = Math.Max(0, redeemedRaw - refundedPts);
			int balance = Math.Max(0, washPts + bonusPts - redeemedPts);
			result.Add(new CustomerCrmSnapshot
			{
				CustomerId = c.CustomerId,
				CustomerCode = c.CustomerCode,
				CustomerName = c.CustomerName,
				ContactNumber = (c.ContactNumber ?? ""),
				EmailAddress = (c.EmailAddress ?? ""),
				VehicleInfo = (c.Address ?? ""),
				VisitCount = visits,
				TotalSpent = totalSpent,
				LastVisitDate = lastVisit,
				DaysSinceLastVisit = daysInactive,
				Segment = segment,
				PointsEarned = washPts,
				PointsBonus = bonusPts,
				PointsRedeemed = redeemedPts,
				PointsBalance = balance
			});
			cBookings = null;
			cTxs = null;
		}
		return (from x in result
			orderby x.TotalSpent descending, x.PointsBalance descending
			select x).ToList();
	}


	protected static int ComputeWashLoyaltyPoints(decimal totalAmount)
	{
		if (totalAmount >= 1100m) return 5;
		if (totalAmount >= 700m) return 4;
		if (totalAmount >= 400m) return 3;
		return 2;
	}

	protected async Task<int?> ResolveTenantBranchScopeAsync(TenantCrmDbContext db, int? requestedBranchId = null)
	{
		bool isAdmin = User.IsInRole("TenantAdmin") || User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
		string? claimBranchId = User.FindFirstValue("BranchId");
		string? claimBranch = User.FindFirstValue("BranchName");
		var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync();
		if (!isAdmin)
		{
			if (!string.IsNullOrWhiteSpace(claimBranchId) && int.TryParse(claimBranchId, out int parsedBranchId) && parsedBranchId > 0)
			{
				return parsedBranchId;
			}
			if (!string.IsNullOrWhiteSpace(claimBranch))
			{
				var matched = branches.FirstOrDefault(b => b.BranchName.Equals(claimBranch, StringComparison.OrdinalIgnoreCase));
				return matched?.BranchId ?? -1;
			}
			return null;
		}
		if (requestedBranchId.HasValue && requestedBranchId.Value > 0)
		{
			return requestedBranchId.Value;
		}
		return null;
	}
}