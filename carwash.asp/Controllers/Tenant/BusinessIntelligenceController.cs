#nullable disable warnings
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using carwash.asp.Services;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using carwash.asp.DTOs.Tenant;

namespace carwash.asp.Controllers;

[ApiController]
[Route("api/tenant")]
[Authorize]
public class BusinessIntelligenceController : TenantControllerBase
{
	public BusinessIntelligenceController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	private async Task<(int? BranchId, string BranchLabel, bool IsLocked)> ResolveBranchScopeAsync(TenantCrmDbContext db, int? requestedBranchId = null)
	{
		bool isAdmin = User.IsInRole("TenantAdmin") || User.IsInRole("Admin") || User.IsInRole("SuperAdmin");
		string? claimBranchId = User.FindFirstValue("BranchId");
		string? claimBranch = User.FindFirstValue("BranchName");
		var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync();

		if (!isAdmin)
		{
			if (!string.IsNullOrWhiteSpace(claimBranchId) && int.TryParse(claimBranchId, out int parsedId) && parsedId > 0)
			{
				var byId = branches.FirstOrDefault(b => b.BranchId == parsedId);
				if (byId != null) return (byId.BranchId, byId.BranchName, true);
			}
			if (!string.IsNullOrWhiteSpace(claimBranch))
			{
				var matched = branches.FirstOrDefault(b => b.BranchName.Equals(claimBranch, StringComparison.OrdinalIgnoreCase));
				if (matched != null) return (matched.BranchId, matched.BranchName, true);
				return (-1, claimBranch, true);
			}
		}

		if (requestedBranchId.HasValue && requestedBranchId.Value > 0)
		{
			var req = branches.FirstOrDefault(b => b.BranchId == requestedBranchId.Value);
			if (req != null) return (req.BranchId, req.BranchName, false);
		}

		return (null, branches.Count > 1 ? $"All {branches.Count} Branches" : "All Branches", false);
	}
	[HttpGet("bi/kpis")]
	public async Task<IActionResult> GetBiKpis([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		DateTime now = DateTime.UtcNow;
		DateTime monthStart = now.AddDays(-30.0);
		var (kpiBranchId, _, _) = await ResolveBranchScopeAsync(db, branchId);
		IQueryable<Booking> kpiBookingsQ = db.Bookings.Include((Booking b) => b.Payments).AsNoTracking();
		if (kpiBranchId.HasValue) kpiBookingsQ = kpiBookingsQ.Where((Booking b) => b.BranchId == kpiBranchId.Value);
		List<Booking> bookings = await kpiBookingsQ.ToListAsync();
		List<Booking> completed = bookings.Where((Booking b) => b.BookingStatus == "Completed").ToList();
		List<Booking> qualifying = bookings.Where(IsQualifyingPaidBooking).ToList();
		decimal totalRevenue = qualifying.Sum((Booking b) => b.TotalAmount);
		decimal monthlyRevenue = qualifying.Where((Booking b) => b.BookingDate >= monthStart).Sum((Booking b) => b.TotalAmount);
		decimal avgTicketValue = ((qualifying.Count > 0) ? Math.Round(totalRevenue / (decimal)qualifying.Count, 2) : 0m);
		int totalBookings = bookings.Count;
		int completedBookings = qualifying.Count;
		double completionRatePercent = ((totalBookings > 0) ? Math.Round((double)completed.Count * 100.0 / (double)totalBookings, 1) : 0.0);
		List<CustomerCrmSnapshot> snapshots = await BuildCustomerCrmSnapshotsAsync(db);
		int totalCustomers = snapshots.Count;
		int repeatCustomers = Enumerable.Count(snapshots, (CustomerCrmSnapshot c) => c.VisitCount >= 2);
		double retentionRatePercent = ((totalCustomers > 0) ? Math.Round((double)repeatCustomers * 100.0 / (double)totalCustomers, 1) : 0.0);
		List<Lead> leads = await db.Leads.AsNoTracking().ToListAsync();
		int totalLeads = Enumerable.Count(leads, (Lead l) => !l.Status.Equals("Invalid", StringComparison.OrdinalIgnoreCase) && !l.Status.Equals("Duplicate", StringComparison.OrdinalIgnoreCase));
		int convertedLeads = Enumerable.Count(leads, (Lead l) => l.Status == "Converted");
		double leadConversionRatePercent = ((totalLeads > 0) ? Math.Round((double)convertedLeads * 100.0 / (double)totalLeads, 1) : 0.0);
		List<CustomerFeedback> feedbacks = await db.CustomerFeedbacks.AsNoTracking().ToListAsync();
		double avgRating = ((feedbacks.Count > 0) ? Math.Round(((IEnumerable<CustomerFeedback>)feedbacks).Average((Func<CustomerFeedback, double>)((CustomerFeedback f) => f.Rating)), 2) : 5.0);
		double positiveFeedbackPercent = ((feedbacks.Count > 0) ? Math.Round((double)Enumerable.Count(feedbacks, (CustomerFeedback f) => f.Rating >= 4) * 100.0 / (double)feedbacks.Count, 1) : 100.0);
		int promoBookingsCount = Enumerable.Count(bookings, (Booking b) => IsQualifyingPaidBooking(b) && (b.PromoRedemptionStatus == "Redeemed" || !string.IsNullOrWhiteSpace(b.AppliedPromoCode)));
		double promoUtilizationRatePercent = ((completedBookings > 0) ? Math.Round((double)promoBookingsCount * 100.0 / (double)completedBookings, 1) : 0.0);
		double referralConversionRatePercent = promoUtilizationRatePercent;
		int activePromotions = await db.Promotions.CountAsync((Promotion p) => p.IsActive && p.StartDate <= now && p.EndDate >= now);
		int completedFollowUps = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Completed");
		int pendingFollowUps = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In");
		var scorecard = new[]
		{
			new
			{
				metric = "Booking Completion Rate",
				category = "Operations",
				valueDisplay = $"{completionRatePercent:F1}%",
				targetDisplay = ">= 80.0%",
				progressPercent = Math.Min(100, (int)Math.Round(completionRatePercent / 0.8)),
				status = ((completionRatePercent >= 80.0) ? "On Target" : "Needs Focus")
			},
			new
			{
				metric = "Repeat Customer Retention",
				category = "Retention",
				valueDisplay = $"{retentionRatePercent:F1}%",
				targetDisplay = ">= 50.0%",
				progressPercent = Math.Min(100, (int)Math.Round(retentionRatePercent / 0.5)),
				status = ((retentionRatePercent >= 50.0) ? "On Target" : "Growing")
			},
			new
			{
				metric = "Lead-to-Customer Conversion",
				category = "Acquisition",
				valueDisplay = $"{leadConversionRatePercent:F1}%",
				targetDisplay = ">= 35.0%",
				progressPercent = Math.Min(100, (int)Math.Round(leadConversionRatePercent / 0.35)),
				status = ((leadConversionRatePercent >= 35.0) ? "On Target" : "Needs Focus")
			},
			new
			{
				metric = "Customer Satisfaction (CSAT)",
				category = "Service Quality",
				valueDisplay = $"{avgRating:F2} / 5.0",
				targetDisplay = ">= 4.50 / 5.0",
				progressPercent = Math.Min(100, (int)Math.Round(avgRating * 20.0)),
				status = ((avgRating >= 4.5) ? "Excellent" : "Monitor")
			},
			new
			{
				metric = "Positive Feedback Ratio",
				category = "Service Quality",
				valueDisplay = $"{positiveFeedbackPercent:F1}%",
				targetDisplay = ">= 85.0%",
				progressPercent = Math.Min(100, (int)Math.Round(positiveFeedbackPercent / 0.85)),
				status = ((positiveFeedbackPercent >= 85.0) ? "On Target" : "Monitor")
			},
			new
			{
				metric = "Promo Utilization Rate",
				category = "Promotions",
				valueDisplay = $"{referralConversionRatePercent:F1}%",
				targetDisplay = ">= 40.0%",
				progressPercent = Math.Min(100, (int)Math.Round(referralConversionRatePercent / 0.4)),
				status = ((referralConversionRatePercent >= 40.0) ? "Strong" : "Opportunity")
			},
			new
			{
				metric = "Average Wash Ticket",
				category = "Revenue",
				valueDisplay = $"₱{avgTicketValue:N2}",
				targetDisplay = "₱450.00",
				progressPercent = Math.Min(100, (int)Math.Round((double)(avgTicketValue / 450m * 100m))),
				status = ((avgTicketValue >= 450m) ? "Above Target" : "Upsell Ready")
			}
		};
		return Ok(new
		{
			totalRevenue, monthlyRevenue, avgTicketValue, totalBookings, completedBookings, completionRatePercent, totalCustomers, repeatCustomers, retentionRatePercent, totalLeads,
			convertedLeads, leadConversionRatePercent, avgRating, positiveFeedbackPercent, promoBookingsCount, promoUtilizationRatePercent, activePromotions, completedFollowUps, pendingFollowUps,
			scorecard
		});
	}

	[HttpGet("bi/graphs")]
	public async Task<IActionResult> GetBiGraphs([FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		DateTime now = DateTime.UtcNow;
		var (graphBranchId, _, _) = await ResolveBranchScopeAsync(db, branchId);
		IQueryable<Booking> graphBookingsQ = db.Bookings.Include((Booking b) => b.Service).Include((Booking b) => b.Payments).AsNoTracking();
		if (graphBranchId.HasValue) graphBookingsQ = graphBookingsQ.Where((Booking b) => b.BranchId == graphBranchId.Value);
		List<Booking> bookings = await graphBookingsQ.ToListAsync();
		List<object> monthlyRevenueTrend = new List<object>();
		for (int i = 5; i >= 0; i--)
		{
			DateTime mStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-i);
			DateTime mEnd = mStart.AddMonths(1);
			List<Booking> mBookings = bookings.Where((Booking b) => b.BookingDate >= mStart && b.BookingDate < mEnd).ToList();
			decimal mRev = mBookings.Where(IsQualifyingPaidBooking).Sum((Booking b) => b.TotalAmount);
			monthlyRevenueTrend.Add(new
			{
				label = mStart.ToString("MMM"),
				revenue = mRev,
				bookings = Enumerable.Count(mBookings, IsQualifyingPaidBooking)
			});
		}
		var serviceMix = (from b in bookings.Where(IsQualifyingPaidBooking)
			group b by (b.Service != null) ? b.Service.ServiceName : "Standard Wash" into g
			select new
			{
				label = g.Key,
				revenue = g.Sum((Booking x) => x.TotalAmount),
				orders = g.Count()
			} into x
			orderby x.revenue descending
			select x).Take(6).ToList();
		List<Lead> leads = await db.Leads.AsNoTracking().ToListAsync();
		string[] funnelStages = new string[5] { "New", "Contacted", "Interested", "Booked", "Converted" };
		var leadFunnel = funnelStages.Select((string st) => new
		{
			label = st,
			count = Enumerable.Count(leads, (Lead l) => l.Status.Equals(st, StringComparison.OrdinalIgnoreCase))
		}).ToList();
		List<CustomerCrmSnapshot> snapshots = await BuildCustomerCrmSnapshotsAsync(db);
		string[] segmentOrder = new string[6] { "Loyal Customer", "Returning Customer", "First-Time Customer", "New Customer", "Inactive / At-Risk", "Win-Back / Retention" };
		var customerSegments = segmentOrder.Select((string seg) => new
		{
			label = seg,
			count = Enumerable.Count(snapshots, (CustomerCrmSnapshot s) => s.Segment == seg)
		}).ToList();
		List<CustomerFeedback> feedbacks = await db.CustomerFeedbacks.AsNoTracking().ToListAsync();
		var ratingDistribution = new int[5] { 5, 4, 3, 2, 1 }.Select((int stars) => new
		{
			label = $"{stars} Star{((stars == 1) ? "" : "s")}",
			count = Enumerable.Count(feedbacks, (CustomerFeedback f) => f.Rating == stars)
		}).ToList();
		int promoRedeemed = Enumerable.Count(bookings, (Booking b) => IsQualifyingPaidBooking(b) && (b.PromoRedemptionStatus == "Redeemed" || !string.IsNullOrWhiteSpace(b.AppliedPromoCode) || (!string.IsNullOrWhiteSpace(b.Notes) && b.Notes.Contains("[Promo:", StringComparison.OrdinalIgnoreCase))));
		int followUpsDone = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Completed");
		var channelAndStatusMix = new[]
		{
			new
			{
				label = "Verified Paid Washes",
				count = Enumerable.Count(bookings, IsQualifyingPaidBooking)
			},
			new
			{
				label = "Completed (Unpaid)",
				count = Enumerable.Count(bookings, (Booking b) => b.BookingStatus == "Completed" && !IsQualifyingPaidBooking(b))
			},
			new
			{
				label = "In Queue / Progress",
				count = Enumerable.Count(bookings, (Booking b) => b.BookingStatus == "In Progress" || b.BookingStatus == "In Queue" || b.BookingStatus == "Pending")
			},
			new
			{
				label = "Promos Redeemed",
				count = promoRedeemed
			},
			new
			{
				label = "Leads Converted",
				count = Enumerable.Count(leads, (Lead l) => l.Status == "Converted")
			},
			new
			{
				label = "Follow-ups Done",
				count = followUpsDone
			}
		};
		return Ok(new { monthlyRevenueTrend, serviceMix, leadFunnel, customerSegments, ratingDistribution, channelAndStatusMix });
	}

	[HttpGet("bi/reports")]
	public async Task<IActionResult> GetBiReports([FromQuery] int days = 0, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using (TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId))
		{
			await EnsureTenantSchemaAsync(db, companyId);
			DateTime? cutoff = ((days > 0) ? new DateTime?(DateTime.UtcNow.AddDays(-days)) : ((DateTime?)null));
			var (scopedBranchId, scopedBranchName, isBranchLocked) = await ResolveBranchScopeAsync(db, branchId);
			IQueryable<Booking> bookingsQuery = db.Bookings.Include((Booking b) => b.Service).Include((Booking b) => b.BookingServices).ThenInclude((BookingService bs) => bs.Service).Include((Booking b) => b.Employee).Include((Booking b) => b.Branch).Include((Booking b) => b.Payments)
				.AsNoTracking();
			if (cutoff.HasValue)
			{
				bookingsQuery = bookingsQuery.Where((Booking b) => b.BookingDate >= ((DateTime?)cutoff).Value);
			}
			List<Booking> allTenantBookings = await bookingsQuery.ToListAsync();
			List<Booking> bookings = scopedBranchId.HasValue ? allTenantBookings.Where((Booking b) => b.BranchId == scopedBranchId.Value).ToList() : allTenantBookings;
			var branchComparisonReport = isBranchLocked
				? new List<object>()
				: (await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).ToListAsync())
					.Select(br =>
					{
						var brList = allTenantBookings.Where(b => b.BranchId == br.BranchId).ToList();
						int brOrders = brList.Count;
						int brPaid = brList.Count(IsQualifyingPaidBooking);
						decimal brRev = brList.Where(IsQualifyingPaidBooking).Sum(b => b.TotalAmount);
						return (object)new
						{
							branchId = br.BranchId,
							branchName = br.BranchName,
							orders = brOrders,
							completedOrders = brPaid,
							grossRevenue = brRev,
							avgPrice = brPaid > 0 ? Math.Round(brRev / brPaid, 2) : 0m
						};
					})
					.ToList();
			var serviceRevenueReport = (from x in (from b in bookings
					group b by (b.Service != null) ? b.Service.ServiceName : "Standard Wash").Select((IGrouping<string, Booking> g) =>
				{
					int orders = g.Count();
					int num = g.Count(IsQualifyingPaidBooking);
					decimal num2 = g.Where(IsQualifyingPaidBooking).Sum((Booking x) => x.TotalAmount);
					return new
					{
						serviceName = g.Key,
						orders = orders,
						completedOrders = num,
						grossRevenue = num2,
						avgPrice = ((num > 0) ? Math.Round(num2 / (decimal)num, 2) : 0m)
					};
				})
				orderby x.grossRevenue descending
				select x).ToList();
			IQueryable<Lead> leadsQuery = db.Leads.AsNoTracking();
			if (cutoff.HasValue)
			{
				leadsQuery = leadsQuery.Where((Lead l) => l.CreatedAt >= ((DateTime?)cutoff).Value);
			}
			var acquisitionFunnelReport = (from x in (from l in await leadsQuery.ToListAsync()
					group l by string.IsNullOrWhiteSpace(l.LeadSource) ? "Walk-in" : l.LeadSource).Select((IGrouping<string, Lead> g) =>
				{
					int num = g.Count((Lead x) => !x.Status.Equals("Invalid", StringComparison.OrdinalIgnoreCase) && !x.Status.Equals("Duplicate", StringComparison.OrdinalIgnoreCase));
					int num2 = g.Count((Lead x) => x.Status == "Converted");
					return new
					{
						channel = g.Key,
						totalProspects = num,
						convertedCount = num2,
						conversionPercent = ((num > 0) ? Math.Round((double)num2 * 100.0 / (double)num, 1) : 0.0),
						estimatedValue = g.Sum((Lead x) => x.EstimatedValue)
					};
				})
				orderby x.totalProspects descending
				select x).ToList();
			var staffProductivityReport = (from x in (await (from e in db.Employees.AsNoTracking()
					where e.IsActive && (!scopedBranchId.HasValue || e.BranchId == scopedBranchId.Value)
					select e).ToListAsync()).Select((Employee emp) =>
				{
					List<Booking> list = bookings.Where((Booking b) => b.EmployeeId == emp.EmployeeId).ToList();
					int count = list.Count;
					int num = Enumerable.Count(list, (Booking b) => b.BookingStatus == "Completed");
					decimal totalRevenue = list.Where(IsQualifyingPaidBooking).Sum((Booking b) => b.TotalAmount);
					return new
					{
						employeeName = emp.EmployeeName,
						position = (emp.Position ?? "Detailer"),
						assignedJobs = count,
						completedJobs = num,
						totalRevenue = totalRevenue,
						completionPercent = ((count > 0) ? Math.Round((double)num * 100.0 / (double)count, 1) : 0.0)
					};
				})
				orderby x.totalRevenue descending
				select x).ToList();
			IQueryable<CustomerFeedback> fbQuery = db.CustomerFeedbacks.AsNoTracking().Where((CustomerFeedback f) => f.IsActive && (!scopedBranchId.HasValue || f.BranchId == scopedBranchId.Value));
			if (cutoff.HasValue)
			{
				fbQuery = fbQuery.Where((CustomerFeedback f) => f.CreatedAt >= ((DateTime?)cutoff).Value);
			}
			List<CustomerFeedback> feedbacks = await fbQuery.ToListAsync();
			List<Promotion> promos = await db.Promotions.AsNoTracking().ToListAsync();
			List<CustomerReferral> refs = new List<CustomerReferral>();
			if (cutoff.HasValue)
			{
				refs = refs.Where((CustomerReferral r) => r.CreatedAt >= cutoff.Value).ToList();
			}
			List<Booking> appliedPromoBookings = bookings.Where((Booking b) => HasPromo(b) && b.BookingStatus != "Cancelled").ToList();
			List<Booking> redeemedPromoBookings = bookings.Where((Booking b) => HasPromo(b) && IsQualifyingPaidBooking(b)).ToList();
			List<object> promotionsAndFeedbackReport = new List<object>
			{
				new
				{
					metric = "Active Promotions Catalog",
					detail = "Active discount & freebie offers available",
					count = Enumerable.Count(promos, (Promotion p) => p.IsActive),
					scoreOrValue = $"{promos.Count} total offers"
				},
				new
				{
					metric = "Promotions Applied (Reserved)",
					detail = "Bookings with promo attached (including pending payment)",
					count = appliedPromoBookings.Count,
					scoreOrValue = $"{appliedPromoBookings.Count} bookings"
				},
				new
				{
					metric = "Actual Promo Redemptions (Paid)",
					detail = "Verified Completed & Paid promo bookings only",
					count = redeemedPromoBookings.Count,
					scoreOrValue = $"₱{redeemedPromoBookings.Sum((Booking b) => b.TotalAmount):N2}"
				},
				new
				{
					metric = "CRM Follow-ups Completed",
					detail = "Completed win-back, promo & recovery outreach",
					count = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Completed"),
					scoreOrValue = $"{await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Pending" || f.Status == "Scheduled")} open"
				},
				new
				{
					metric = "Customer Satisfaction Reviews",
					detail = "Average rating & 4-5 star satisfaction",
					count = feedbacks.Count,
					scoreOrValue = ((feedbacks.Count > 0) ? $"{feedbacks.Average((CustomerFeedback f) => f.Rating):F2} ★" : "5.00 ★")
				},
				new
				{
					metric = "Low-Rating Recovery Cases (<=3★)",
					detail = "Reviews needing manager follow-up",
					count = Enumerable.Count(feedbacks, (CustomerFeedback f) => f.Rating <= 3),
					scoreOrValue = ((Enumerable.Count(feedbacks, (CustomerFeedback f) => f.Rating <= 3) == 0) ? "All Clear" : "Action Needed")
				}
			};
			return Ok(new { days, scopedBranchName, isBranchLocked, serviceRevenueReport, acquisitionFunnelReport, staffProductivityReport, promotionsAndFeedbackReport, branchComparisonReport });
		}
		static bool HasPromo(Booking b)
		{
			return !string.IsNullOrWhiteSpace(b.AppliedPromoCode) || (!string.IsNullOrWhiteSpace(b.Notes) && b.Notes.Contains("[Promo:", StringComparison.OrdinalIgnoreCase));
		}
	}

	[HttpGet("bi/actions")]
	public async Task<IActionResult> GetBiActions()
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
		HashSet<int> openSet = new HashSet<int>(await (from f in db.FollowUps.AsNoTracking()
			where f.CustomerId != (int?)null && (f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In")
			select f.CustomerId.Value).Distinct().ToListAsync());
		List<object> actions = new List<object>();
		int winBackCount = 0;
		int uncontactedLeads = 0;
		int recoveryAlerts = 0;
		int vipOpportunities = 0;
		foreach (CustomerFeedback fb in await (from f in db.CustomerFeedbacks.Include((CustomerFeedback f) => f.Customer).AsNoTracking().Where((CustomerFeedback f) => f.IsActive)
			where f.Rating <= 3 && f.Customer != null && f.Customer.IsActive
			orderby f.CreatedAt descending
			select f).Take(10).ToListAsync())
		{
			if (!openSet.Contains(fb.CustomerId))
			{
				recoveryAlerts++;
				actions.Add(new
				{
					actionType = "RECOVERY_FOLLOWUP",
					priority = "High",
					category = "Service Recovery",
					targetId = fb.CustomerId,
					targetName = fb.Customer.CustomerName,
					contact = (fb.Customer.ContactNumber ?? ""),
					insight = $"Submitted {fb.Rating}/5 rating ({fb.FeedbackType})",
					recommendedAction = "Schedule Manager Recovery Follow-up"
				});
			}
		}
		foreach (Lead l in await (from lead in db.Leads.AsNoTracking()
			where lead.Status == "New"
			orderby lead.CreatedAt descending
			select lead).Take(12).ToListAsync())
		{
			uncontactedLeads++;
			actions.Add(new
			{
				actionType = "CONTACT_LEAD",
				priority = "Medium",
				category = "Lead Conversion",
				targetId = l.LeadId,
				targetName = l.CustomerName,
				contact = l.ContactNumber,
				insight = $"New lead via {l.LeadSource} (Est. ₱{l.EstimatedValue:N0}) awaiting initial outreach",
				recommendedAction = "Mark Contacted & Log Outreach Activity"
			});
		}
		foreach (CustomerCrmSnapshot c in snapshots.Where((CustomerCrmSnapshot s) => s.Segment == "Inactive / At-Risk" && !openSet.Contains(s.CustomerId)).Take(12))
		{
			winBackCount++;
			actions.Add(new
			{
				actionType = "WINBACK_FOLLOWUP",
				priority = ((c.DaysSinceLastVisit >= 90) ? "High" : "Medium"),
				category = "Customer Retention",
				targetId = c.CustomerId,
				targetName = c.CustomerName,
				contact = c.ContactNumber,
				insight = $"{c.Segment}: {c.DaysSinceLastVisit} days since last paid wash ({c.VisitCount} paid visits, ₱{c.TotalSpent:N0} LTV)",
				recommendedAction = "Queue Win-Back Follow-up & Promo Offer"
			});
		}
		DateTime vipCooldownCutoff = DateTime.UtcNow.AddDays(-30.0);
		HashSet<int> recentVipBonusCustIds = (await (from t in db.CustomerLoyaltyTransactions.AsNoTracking()
			where t.TransactionType == "Bonus" && t.RewardTitle != null && t.RewardTitle.Contains("VIP") && t.CreatedAt >= vipCooldownCutoff
			select t.CustomerId).Distinct().ToListAsync()).ToHashSet();
		foreach (CustomerCrmSnapshot v in snapshots.Where((CustomerCrmSnapshot s) => s.Segment == "Loyal Customer" && !recentVipBonusCustIds.Contains(s.CustomerId)).Take(6))
		{
			vipOpportunities++;
			actions.Add(new
			{
				actionType = "VIP_BONUS",
				priority = "Opportunity",
				category = "Loyalty Appreciation",
				targetId = v.CustomerId,
				targetName = v.CustomerName,
				contact = v.ContactNumber,
				insight = $"Loyal Customer with {v.VisitCount} paid washes & ₱{v.TotalSpent:N0} spend ({v.PointsBalance} pts)",
				recommendedAction = "Award +25 Loyalty Appreciation Points"
			});
		}
		return Ok(new
		{
			summary = new
			{
				totalActions = actions.Count,
				winBackCount = winBackCount,
				uncontactedLeads = uncontactedLeads,
				recoveryAlerts = recoveryAlerts,
				vipOpportunities = vipOpportunities
			},
			actions = actions
		});
	}

	[HttpPost("bi/actions/execute")]
	[Authorize(Roles = "SuperAdmin,TenantAdmin,Admin,Manager")]
	public async Task<IActionResult> ExecuteBiAction([FromBody] ExecuteBiActionDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		if (string.IsNullOrWhiteSpace(dto.ActionType) || dto.TargetId <= 0)
		{
			return BadRequest(new
			{
				message = "ActionType and valid TargetId are required."
			});
		}
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		string actorEmail = User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress") ?? "admin@carwashcrm.com";
		DateTime now = DateTime.UtcNow;
		switch (dto.ActionType.Trim().ToUpperInvariant())
		{
		case "WINBACK_FOLLOWUP":
		{
			Customer cust2 = await db.Customers.FindAsync(dto.TargetId);
			if (cust2 == null)
			{
				return NotFound(new
				{
					message = "Customer not found."
				});
			}
			db.FollowUps.Add(new FollowUp
			{
				CustomerId = cust2.CustomerId,
				Subject = "BI Win-Back Outreach: " + cust2.CustomerName,
				Notes = (string.IsNullOrWhiteSpace(dto.Notes) ? "Generated from BI Actions. Recommendation: Call/SMS customer with a return wash offer." : dto.Notes.Trim()),
				ScheduledDate = now,
				Status = "Pending",
				CreatedAt = now
			});
			await db.SaveChangesAsync();
			return Ok(new
			{
				success = true,
				message = "Win-back follow-up queued for " + cust2.CustomerName + "."
			});
		}
		case "RECOVERY_FOLLOWUP":
		{
			Customer cust3 = await db.Customers.FindAsync(dto.TargetId);
			if (cust3 == null)
			{
				return NotFound(new
				{
					message = "Customer not found."
				});
			}
			db.FollowUps.Add(new FollowUp
			{
				CustomerId = cust3.CustomerId,
				Subject = "BI Service Recovery: " + cust3.CustomerName,
				Notes = (string.IsNullOrWhiteSpace(dto.Notes) ? "Priority service recovery outreach triggered from BI Actions due to low rating." : dto.Notes.Trim()),
				ScheduledDate = now,
				Status = "Pending",
				CreatedAt = now
			});
			await db.SaveChangesAsync();
			return Ok(new
			{
				success = true,
				message = "Service recovery follow-up created for " + cust3.CustomerName + "."
			});
		}
		case "CONTACT_LEAD":
		{
			Lead lead = await db.Leads.FindAsync(dto.TargetId);
			if (lead == null)
			{
				return NotFound(new
				{
					message = "Lead not found."
				});
			}
			lead.Status = "Contacted";
			lead.Notes = (string.IsNullOrWhiteSpace(lead.Notes) ? ("Contacted via BI Actions by " + actorEmail) : (lead.Notes + " | Contacted via BI Actions"));
			lead.UpdatedAt = now;
			db.Activities.Add(new Activity
			{
				ActivityType = "Call",
				Subject = "Initial BI Lead Outreach: " + lead.CustomerName,
				Description = $"Followed up with {lead.CustomerName} ({lead.ContactNumber}) from {lead.LeadSource}.",
				Status = "Completed",
				DueDate = now,
				CreatedAt = now
			});
			await db.SaveChangesAsync();
			return Ok(new
			{
				success = true,
				message = "Lead '" + lead.CustomerName + "' marked Contacted and activity logged."
			});
		}
		case "VIP_BONUS":
		{
			Customer cust = await db.Customers.FindAsync(dto.TargetId);
			if (cust == null)
			{
				return NotFound(new
				{
					message = "Customer not found."
				});
			}
			db.CustomerLoyaltyTransactions.Add(new CustomerLoyaltyTransaction
			{
				CustomerId = cust.CustomerId,
				PointsDelta = 25,
				TransactionType = "Bonus",
				RewardTitle = "VIP Champion Appreciation Bonus",
				Notes = (dto.Notes?.Trim() ?? "Awarded from BI Actions retention engine"),
				CreatedByEmail = actorEmail,
				CreatedAt = now
			});
			await db.SaveChangesAsync();
			return Ok(new
			{
				success = true,
				message = "Awarded +25 VIP loyalty points to " + cust.CustomerName + "."
			});
		}
		default:
			return BadRequest(new
			{
				message = "Unsupported BI action type '" + dto.ActionType + "'."
			});
		}
	}

	[HttpGet("bi/retentions")]
	public async Task<IActionResult> GetBiRetentions([FromQuery] string? segment = null, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("BIAnalytics", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		var (retBranchId, _, _) = await ResolveBranchScopeAsync(db, branchId);
		List<CustomerCrmSnapshot> all = await BuildCustomerCrmSnapshotsAsync(db);
		if (retBranchId.HasValue)
		{
			var branchCustIds = new HashSet<int>(await db.Bookings.AsNoTracking().Where(b => b.BranchId == retBranchId.Value).Select(b => b.CustomerId).Distinct().ToListAsync());
			all = all.Where(c => branchCustIds.Contains(c.CustomerId)).ToList();
		}
		int totalCustomers = all.Count;
		int repeatCustomers = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.VisitCount >= 2);
		double retentionRatePercent = ((totalCustomers > 0) ? Math.Round((double)repeatCustomers * 100.0 / (double)totalCustomers, 1) : 0.0);
		decimal totalRev = all.Sum((CustomerCrmSnapshot c) => c.TotalSpent);
		decimal avgClv = ((totalCustomers > 0) ? Math.Round(totalRev / (decimal)totalCustomers, 2) : 0m);
		int openWinBackFollowUps = await db.FollowUps.CountAsync((FollowUp f) => f.Status == "Pending" || f.Status == "Scheduled" || f.Status == "Returned - Booking Made" || f.Status == "Returned - Checked In");
		(string Seg, string Strategy)[] segmentDefs = new (string, string)[6]
		{
			("Loyal Customer", "Exclusive perks, priority bay booking & loyalty bonus points"),
			("Returning Customer", "Encourage upgrade packages & loyalty point rewards"),
			("First-Time Customer", "Second-visit welcome discount & post-wash satisfaction check"),
			("New Customer", "Convert initial inquiry/registration into first paid wash"),
			("Inactive / At-Risk", "30+ day comeback promo offer & personalized follow-up call"),
			("Win-Back / Retention", "Active outreach recovery — convert return booking into paid wash")
		};
		var cohorts = segmentDefs.Select(((string Seg, string Strategy) def) =>
		{
			List<CustomerCrmSnapshot> list = all.Where((CustomerCrmSnapshot c) => c.Segment == def.Seg).ToList();
			int count = list.Count;
			decimal num = list.Sum((CustomerCrmSnapshot c) => c.TotalSpent);
			return new
			{
				segment = def.Seg,
				customers = count,
				sharePercent = ((totalCustomers > 0) ? Math.Round((double)count * 100.0 / (double)totalCustomers, 1) : 0.0),
				avgVisits = ((count > 0) ? Math.Round(list.Average((CustomerCrmSnapshot x) => x.VisitCount), 1) : 0.0),
				totalRevenue = num,
				avgClv = ((count > 0) ? Math.Round(num / (decimal)count, 2) : 0m),
				recommendedStrategy = def.Strategy
			};
		}).ToList();
		List<CustomerCrmSnapshot> filtered = ((!string.IsNullOrWhiteSpace(segment) && !segment.Equals("All", StringComparison.OrdinalIgnoreCase)) ? all.Where((CustomerCrmSnapshot c) => c.Segment.Equals(segment, StringComparison.OrdinalIgnoreCase)).ToList() : all);
		var recentTxs = await (from t in (from t in db.CustomerLoyaltyTransactions.Include((CustomerLoyaltyTransaction t) => t.Customer).AsNoTracking()
				orderby t.CreatedAt descending
				select t).Take(30)
			select new
			{
				TransactionId = t.TransactionId,
				CustomerId = t.CustomerId,
				CustomerName = ((t.Customer != null) ? t.Customer.CustomerName : "Customer"),
				PointsDelta = t.PointsDelta,
				TransactionType = t.TransactionType,
				RewardTitle = t.RewardTitle,
				Notes = t.Notes,
				CreatedByEmail = t.CreatedByEmail,
				CreatedAt = t.CreatedAt
			}).ToListAsync();
		int loyalCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Loyal Customer");
		int returningCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Returning Customer");
		int firstTimeCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "First-Time Customer");
		int newCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "New Customer");
		int inactiveCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Inactive / At-Risk");
		int winBackCount = Enumerable.Count(all, (CustomerCrmSnapshot c) => c.Segment == "Win-Back / Retention");
		return Ok(new
		{
			summary = new
			{
				totalCustomers = totalCustomers,
				repeatCustomers = repeatCustomers,
				retentionRatePercent = retentionRatePercent,
				totalRevenue = totalRev,
				avgClv = avgClv,
				loyalCount = loyalCount,
				returningCount = returningCount,
				firstTimeCount = firstTimeCount,
				newCount = newCount,
				inactiveCount = inactiveCount,
				winBackCount = winBackCount,
				vipCount = loyalCount,
				regularCount = returningCount + firstTimeCount,
				atRiskCount = inactiveCount,
				dormantCount = winBackCount,
				totalPointsAvailable = all.Sum((CustomerCrmSnapshot c) => c.PointsBalance),
				openWinBackFollowUps = openWinBackFollowUps
			},
			cohorts = cohorts,
			customers = filtered,
			recentTransactions = recentTxs
		});
	}
}