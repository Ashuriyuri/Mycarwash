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

[ApiController]
[Route("api/tenant")]
[Authorize]
public class TenantDashboardController : TenantControllerBase
{
	public TenantDashboardController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("entitlements")]
	public async Task<IActionResult> GetEntitlements()
	{
		TenantAccessResult access = await ValidateAccessAsync(null);
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		return Ok(new
		{
			companyId = access.CompanyId,
			planCode = access.PlanCode,
			planName = access.PlanName,
			enabledModules = access.EnabledModules.OrderBy((string m) => m, StringComparer.OrdinalIgnoreCase).ToList()
		});
	}

	[HttpGet("dashboard")]
	public async Task<IActionResult> GetDashboard([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("Dashboard");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		DateTime today = DateTime.UtcNow.Date;
		DateTime tomorrow = today.AddDays(1.0);
		var (dashBranchId, _, _) = await ResolveBranchScopeAsync(db, branchId);
		IQueryable<Booking> dashBookings = db.Bookings.AsNoTracking();
		if (dashBranchId.HasValue) dashBookings = dashBookings.Where((Booking b) => b.BranchId == dashBranchId.Value);
		int totalCustomers = await db.Customers.CountAsync((Customer c) => c.IsActive);
		await dashBookings.CountAsync();
		int todayBookings = await dashBookings.CountAsync((Booking b) => b.BookingDate >= today && b.BookingDate < tomorrow);
		int pendingBookings = await dashBookings.CountAsync((Booking b) => b.BookingStatus == "Pending" || b.BookingStatus == "In Queue");
		int confirmedBookings = await dashBookings.CountAsync((Booking b) => b.BookingStatus == "Confirmed");
		int inProgressBookings = await dashBookings.CountAsync((Booking b) => b.BookingStatus == "In Progress");
		int completedBookings = await dashBookings.CountAsync((Booking b) => b.BookingStatus == "Completed");
		int cancelledBookings = await dashBookings.CountAsync((Booking b) => b.BookingStatus == "Cancelled");
		int activeServices = await db.Services.CountAsync((Service s) => s.IsActive);
		int activeEmployees = await db.Employees.CountAsync((Employee e) => e.IsActive && (!dashBranchId.HasValue || e.BranchId == dashBranchId.Value));
		int totalFeedback = await db.CustomerFeedbacks.CountAsync((CustomerFeedback f) => f.IsActive && (!dashBranchId.HasValue || f.BranchId == dashBranchId.Value));
		double num = ((totalFeedback <= 0) ? 5.0 : (await db.CustomerFeedbacks.Where((CustomerFeedback f) => f.IsActive && (!dashBranchId.HasValue || f.BranchId == dashBranchId.Value)).AverageAsync((CustomerFeedback f) => (double)f.Rating)));
		double avgRating = num;
		var recentBookings = await (from b in (from b in dashBookings.Include((Booking b) => b.Customer).Include((Booking b) => b.Service).Include((Booking b) => b.Employee)
				orderby b.CreatedAt descending
				select b).Take(10)
			select new
			{
				BookingId = b.BookingId,
				BookingCode = b.BookingCode,
				CustomerName = ((b.Customer != null) ? b.Customer.CustomerName : "Walk-in Customer"),
				CustomerPhone = ((b.Customer != null) ? b.Customer.ContactNumber : ""),
				ServiceName = ((b.Service != null) ? b.Service.ServiceName : "Standard Wash"),
				EmployeeName = ((b.Employee != null) ? b.Employee.EmployeeName : "Unassigned"),
				BookingStatus = b.BookingStatus,
				TotalAmount = b.TotalAmount,
				BookingDate = b.BookingDate,
				CreatedAt = b.CreatedAt
			}).ToListAsync();
		var recentFeedbacks = await (from f in (from f in db.CustomerFeedbacks.Include((CustomerFeedback f) => f.Customer).AsNoTracking().Where((CustomerFeedback f) => f.IsActive && (!dashBranchId.HasValue || f.BranchId == dashBranchId.Value))
				orderby f.CreatedAt descending
				select f).Take(8)
			select new
			{
				FeedbackId = f.FeedbackId,
				CustomerName = ((f.Customer != null) ? f.Customer.CustomerName : "Customer"),
				FeedbackType = (f.FeedbackType ?? "General / Overall Experience"),
				Rating = f.Rating,
				Comments = (f.Comments ?? ""),
				CreatedAt = f.CreatedAt
			}).ToListAsync();
		bool hasLeads = access.EnabledModules.Contains("ManageLeads");
		bool hasPromos = access.EnabledModules.Contains("PromotionOffers");
		bool hasFollowUps = access.EnabledModules.Contains("ActivitiesFollowUps");
		int totalLeads = 0;
		int newLeads = 0;
		int convertedLeads = 0;
		List<object> recentLeads = new List<object>();
		if (hasLeads)
		{
			totalLeads = await db.Leads.CountAsync();
			newLeads = await db.Leads.CountAsync((Lead l) => l.Status == "New");
			convertedLeads = await db.Leads.CountAsync((Lead l) => l.Status == "Converted");
			recentLeads.AddRange(await (from l in (from l in db.Leads.Include((Lead l) => l.AssignedEmployee)
					orderby l.CreatedAt descending
					select l).Take(5)
				select new
				{
					LeadId = l.LeadId,
					LeadCode = l.LeadCode,
					CustomerName = l.CustomerName,
					ContactNumber = l.ContactNumber,
					LeadSource = l.LeadSource,
					Status = l.Status,
					EstimatedValue = l.EstimatedValue,
					AssignedTo = ((l.AssignedEmployee != null) ? l.AssignedEmployee.EmployeeName : "Unassigned"),
					CreatedAt = l.CreatedAt
				}).ToListAsync());
		}
		int num2 = (hasPromos ? (await db.Promotions.CountAsync((Promotion p) => p.IsActive && p.StartDate <= DateTime.UtcNow && p.EndDate >= DateTime.UtcNow)) : 0);
		int activePromotions = num2;
		int pendingFollowUps = 0;
		int overdueActivities = 0;
		List<object> recentActivities = new List<object>();
		if (hasFollowUps)
		{
			pendingFollowUps = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In");
			overdueActivities = await db.Activities.CountAsync((Activity a) => a.Status == "Pending" && a.DueDate.HasValue && a.DueDate.Value < DateTime.UtcNow);
			recentActivities.AddRange(await (from a in (from a in db.Activities.Include((Activity a) => a.Customer)
					orderby a.CreatedAt descending
					select a).Take(5)
				select new
				{
					ActivityId = a.ActivityId,
					ActivityType = a.ActivityType,
					Subject = a.Subject,
					CustomerName = ((a.Customer != null) ? a.Customer.CustomerName : "General"),
					Status = a.Status,
					DueDate = a.DueDate,
					CreatedAt = a.CreatedAt
				}).ToListAsync());
		}
		Company company = await _masterContext.Companies.FindAsync(companyId);
		return Ok(new
		{
			companyId = companyId,
			companyCode = (company?.CompanyCode ?? "TENANT-001"),
			companyName = (company?.CompanyName ?? "Tenant 1"),
			planCode = access.PlanCode,
			planName = access.PlanName,
			enabledModules = access.EnabledModules.OrderBy((string m) => m, StringComparer.OrdinalIgnoreCase).ToList(),
			totalCustomers = totalCustomers,
			totalLeads = totalLeads,
			newLeads = newLeads,
			convertedLeads = convertedLeads,
			todayBookings = todayBookings,
			pendingBookings = pendingBookings,
			confirmedBookings = confirmedBookings,
			inProgressBookings = inProgressBookings,
			completedBookings = completedBookings,
			cancelledBookings = cancelledBookings,
			activeServices = activeServices,
			activeEmployees = activeEmployees,
			activePromotions = activePromotions,
			pendingFollowUps = pendingFollowUps,
			overdueActivities = overdueActivities,
			recentBookings = recentBookings,
			recentFeedbacks = recentFeedbacks,
			recentLeads = recentLeads,
			recentActivities = recentActivities,
			avgRating = avgRating,
			totalFeedback = totalFeedback
		});
	}


	[HttpGet("reports/summary")]
	public async Task<IActionResult> GetReportsSummary([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		var (dashBranchId, _, _) = await ResolveBranchScopeAsync(db, branchId);
		IQueryable<Booking> dashBookings = db.Bookings.AsNoTracking();
		if (dashBranchId.HasValue) dashBookings = dashBookings.Where((Booking b) => b.BranchId == dashBranchId.Value);
		List<Booking> paidQualifying = await (from b in dashBookings.Include((Booking b) => b.Service).Include((Booking b) => b.Payments)
			where b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid")
			select b).ToListAsync();
		decimal totalSales = paidQualifying.Sum((Booking b) => b.TotalAmount);
		int totalBookings = await dashBookings.CountAsync();
		int completedBookings = paidQualifying.Count;
		int totalCustomers = await db.Customers.CountAsync((Customer c) => c.IsActive);
		double avgRating = (await ((IQueryable<CustomerFeedback>)db.CustomerFeedbacks).Select((Expression<Func<CustomerFeedback, double?>>)((CustomerFeedback f) => (double)f.Rating)).AverageAsync()) ?? 5.0;
		var topServices = (from b in paidQualifying
			group b by (b.Service != null) ? b.Service.ServiceName : "Standard Wash" into g
			select new
			{
				ServiceName = g.Key,
				Count = g.Count(),
				Revenue = g.Sum((Booking x) => x.TotalAmount)
			} into x
			orderby x.Revenue descending
			select x).Take(5).ToList();
		return Ok(new
		{
			totalSales = totalSales,
			totalBookings = totalBookings,
			completedBookings = completedBookings,
			totalCustomers = totalCustomers,
			averageFeedbackRating = Math.Round(avgRating, 1),
			topServices = topServices
		});
	}


	[HttpGet("crm/clv-insights")]
	public async Task<IActionResult> GetClvInsights()
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		List<CustomerCrmSnapshot> snapshots = await BuildCustomerCrmSnapshotsAsync(db);
		int totalCustomers = snapshots.Count;
		int repeatCustomers = Enumerable.Count(snapshots, (CustomerCrmSnapshot c) => c.VisitCount >= 2);
		double repeatRate = ((totalCustomers > 0) ? Math.Round((double)repeatCustomers * 100.0 / (double)totalCustomers, 1) : 0.0);
		decimal totalRevenue = snapshots.Sum((CustomerCrmSnapshot c) => c.TotalSpent);
		decimal avgClv = ((totalCustomers > 0) ? Math.Round(totalRevenue / (decimal)totalCustomers, 2) : 0m);
		decimal vipRevenue = snapshots.Where((CustomerCrmSnapshot c) => c.Segment == "Loyal Customer").Sum((CustomerCrmSnapshot c) => c.TotalSpent);
		double vipShare = ((totalRevenue > 0m) ? Math.Round((double)(vipRevenue * 100m / totalRevenue), 1) : 0.0);
		var segmentBreakdown = (from c in snapshots
			group c by c.Segment into g
			select new
			{
				Segment = g.Key,
				CustomerCount = g.Count(),
				TotalRevenue = g.Sum((CustomerCrmSnapshot x) => x.TotalSpent),
				AvgVisits = Math.Round(g.Average((CustomerCrmSnapshot x) => x.VisitCount), 1)
			} into x
			orderby x.TotalRevenue descending
			select x).ToList();
		var topServices = await (from b in db.Bookings.Include((Booking b) => b.Service).Include((Booking b) => b.Payments).AsNoTracking()
			where b.BookingStatus == "Completed" && b.Payments.Any((Payment p) => p.PaymentStatus == "Paid")
			group b by (b.Service != null) ? b.Service.ServiceName : "Standard Wash" into g
			select new
			{
				ServiceName = g.Key,
				Orders = g.Count(),
				Revenue = g.Sum((Booking b) => b.TotalAmount)
			} into x
			orderby x.Revenue descending
			select x).Take(10).ToListAsync();
		return Ok(new
		{
			totalCustomers = totalCustomers,
			repeatCustomers = repeatCustomers,
			repeatRatePercent = repeatRate,
			totalRevenue = totalRevenue,
			avgClv = avgClv,
			vipRevenue = vipRevenue,
			vipRevenueSharePercent = vipShare,
			segmentBreakdown = segmentBreakdown,
			topVipCustomers = snapshots.Take(10).ToList(),
			topServices = topServices
		});
	}

	private async Task<(int? BranchId, string BranchLabel, bool IsLocked)> ResolveBranchScopeAsync(TenantCrmDbContext db, int? requestedBranchId = null)
	{
		bool isAdmin = User.IsInRole("TenantAdmin") || User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
		string? claimBranch = User.FindFirstValue("BranchName");
		var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync();

		if (!isAdmin && !string.IsNullOrWhiteSpace(claimBranch))
		{
			var matched = branches.FirstOrDefault(b => b.BranchName.Equals(claimBranch, StringComparison.OrdinalIgnoreCase));
			if (matched != null)
			{
				return (matched.BranchId, matched.BranchName, true);
			}
			return (-1, claimBranch, true);
		}

		if (requestedBranchId.HasValue && requestedBranchId.Value > 0)
		{
			var req = branches.FirstOrDefault(b => b.BranchId == requestedBranchId.Value);
			if (req != null)
			{
				return (req.BranchId, req.BranchName, false);
			}
		}

		return (null, branches.Count > 1 ? $"All {branches.Count} Branches" : "All Branches", false);
	}
}
