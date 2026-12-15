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
public class LeadsController : TenantControllerBase
{
	public LeadsController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("leads")]
	public async Task<IActionResult> GetLeads([FromQuery] string? status, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
		IQueryable<Lead> query = db.Leads.Include((Lead l) => l.AssignedEmployee).Include((Lead l) => l.Branch).AsNoTracking();
		if (scopedBranchId.HasValue) query = query.Where((Lead l) => l.BranchId == scopedBranchId.Value);
		if (string.Equals(status, "Archived", StringComparison.OrdinalIgnoreCase))
		{
			query = query.Where((Lead l) => l.Status == "Archived");
		}
		else
		{
			query = query.Where((Lead l) => l.Status != "Archived");
			if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
			{
				query = query.Where((Lead l) => l.Status == status);
			}
		}
		return Ok(await (from l in query
			orderby l.CreatedAt descending
			select new
			{
				LeadId = l.LeadId,
				LeadCode = l.LeadCode,
				CustomerName = l.CustomerName,
				FullName = l.CustomerName,
				ContactNumber = l.ContactNumber,
				PhoneNumber = l.ContactNumber,
				EmailAddress = l.EmailAddress,
				VehicleModel = l.VehicleModel,
				EstimatedValue = l.EstimatedValue,
				LeadSource = l.LeadSource,
				Status = l.Status,
				Notes = l.Notes,
				BranchId = l.BranchId,
				BranchName = ((l.Branch != null) ? l.Branch.BranchName : ""),
				AssignedEmployeeName = ((l.AssignedEmployee != null) ? l.AssignedEmployee.EmployeeName : "Unassigned"),
				CreatedAt = l.CreatedAt
			}).ToListAsync());
	}

	[HttpPost("leads")]
	public async Task<IActionResult> CreateLead([FromBody] CreateLeadDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		string leadCode = await GenerateUniqueCodeAsync(db.Leads.Select((Lead l) => l.LeadCode), "LEAD-");
		Lead lead = new Lead
		{
			LeadCode = leadCode,
			CustomerName = dto.CustomerName.Trim(),
			ContactNumber = (dto.ContactNumber?.Trim() ?? ""),
			EmailAddress = dto.EmailAddress?.Trim(),
			VehicleModel = dto.VehicleModel?.Trim(),
			EstimatedValue = dto.EstimatedValue,
			LeadSource = (string.IsNullOrWhiteSpace(dto.LeadSource) ? "Walk-in" : dto.LeadSource),
			Status = "New",
			Notes = dto.Notes,
			AssignedEmployeeId = ((dto.AssignedEmployeeId > 0) ? dto.AssignedEmployeeId : ((int?)null)),
			BranchId = await ResolveTenantBranchScopeAsync(db, null),
			CreatedAt = DateTime.UtcNow
		};
		db.Leads.Add(lead);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			leadId = lead.LeadId,
			leadCode = lead.LeadCode,
			message = "Lead recorded successfully."
		});
	}

	[HttpPost("leads/{id}/convert")]
	public async Task<IActionResult> ConvertLeadToCustomer(int id, [FromBody] ConvertLeadRequestDto? req)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Lead lead = await db.Leads.FindAsync(id);
		if (lead == null)
		{
			return NotFound(new
			{
				message = "Lead not found."
			});
		}
		string custName = ((!string.IsNullOrWhiteSpace(req?.CustomerName)) ? req.CustomerName.Trim() : lead.CustomerName);
		string phone = ((!string.IsNullOrWhiteSpace(req?.ContactNumber)) ? req.ContactNumber.Trim() : lead.ContactNumber);
		string email = ((!string.IsNullOrWhiteSpace(req?.EmailAddress)) ? req.EmailAddress.Trim() : (lead.EmailAddress ?? ""));
		string addressVeh;
		if (string.IsNullOrWhiteSpace(req?.VehicleModel))
		{
			addressVeh = ((!string.IsNullOrWhiteSpace(req?.Address)) ? req.Address.Trim() : (lead.VehicleModel ?? ""));
		}
		else
		{
			addressVeh = req.VehicleModel.Trim();
		}
		Customer customer;
		if (req != null && req.ExistingCustomerId.HasValue && req.ExistingCustomerId.Value > 0)
		{
			Customer existing = await db.Customers.FindAsync(req.ExistingCustomerId.Value);
			if (existing == null)
			{
				return BadRequest(new
				{
					message = "Selected existing customer not found."
				});
			}
			customer = existing;
			if (!string.IsNullOrWhiteSpace(addressVeh))
			{
				customer.Address = addressVeh;
			}
			if (!string.IsNullOrWhiteSpace(email))
			{
				customer.EmailAddress = email;
			}
			if (!string.IsNullOrWhiteSpace(phone))
			{
				customer.ContactNumber = phone;
			}
			await db.SaveChangesAsync();
		}
		else
		{
			Customer dup = await db.Customers.FirstOrDefaultAsync((Customer c) => c.IsActive && ((!string.IsNullOrEmpty(phone) && c.ContactNumber == phone) || (!string.IsNullOrEmpty(email) && c.EmailAddress == email)));
			if (dup != null)
			{
				customer = dup;
				if (!string.IsNullOrWhiteSpace(addressVeh))
				{
					customer.Address = addressVeh;
				}
				await db.SaveChangesAsync();
			}
			else
			{
				string convCode = await GenerateUniqueCodeAsync(db.Customers.Select((Customer c) => c.CustomerCode), "CUST-");
				customer = new Customer
				{
					CustomerCode = convCode,
					CustomerName = custName,
					ContactNumber = phone,
					EmailAddress = email,
					Address = addressVeh,
					IsActive = true,
					CreatedAt = DateTime.UtcNow
				};
				db.Customers.Add(customer);
				await db.SaveChangesAsync();
			}
		}
		lead.Status = "Converted";
		lead.ConvertedCustomerId = customer.CustomerId;
		if (!string.IsNullOrWhiteSpace(req?.Notes))
		{
			lead.Notes = (string.IsNullOrWhiteSpace(lead.Notes) ? req.Notes : (lead.Notes + " | " + req.Notes));
		}
		lead.UpdatedAt = DateTime.UtcNow;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			customerId = customer.CustomerId,
			customerCode = customer.CustomerCode,
			message = "Lead successfully converted and associated with Customer record!"
		});
	}

	[HttpPut("leads/{id}")]
	public async Task<IActionResult> UpdateLead(int id, [FromBody] CreateLeadDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Lead lead = await db.Leads.FindAsync(id);
		if (lead == null)
		{
			return NotFound(new
			{
				message = "Lead not found."
			});
		}
		lead.CustomerName = dto.CustomerName.Trim();
		lead.ContactNumber = dto.ContactNumber?.Trim() ?? "";
		lead.EmailAddress = dto.EmailAddress?.Trim();
		lead.VehicleModel = dto.VehicleModel?.Trim();
		lead.EstimatedValue = dto.EstimatedValue;
		lead.LeadSource = (string.IsNullOrWhiteSpace(dto.LeadSource) ? lead.LeadSource : dto.LeadSource);
		lead.Notes = dto.Notes;
		if (dto.AssignedEmployeeId.HasValue && dto.AssignedEmployeeId.Value > 0)
		{
			lead.AssignedEmployeeId = dto.AssignedEmployeeId.Value;
		}
		lead.UpdatedAt = DateTime.UtcNow;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Lead updated successfully."
		});
	}

	[HttpPut("leads/{id}/restore")]
	public async Task<IActionResult> RestoreLead(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads", "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Lead lead = await db.Leads.FindAsync(id);
		if (lead == null)
		{
			return NotFound(new
			{
				message = "Lead not found."
			});
		}
		lead.Status = "New";
		lead.UpdatedAt = DateTime.UtcNow;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Lead restored to New."
		});
	}

	[HttpPut("leads/{id}/status")]
	public async Task<IActionResult> UpdateLeadStatus(int id, [FromBody] UpdateLeadStatusDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Lead lead = await db.Leads.FindAsync(id);
		if (lead == null)
		{
			return NotFound(new
			{
				message = "Lead not found."
			});
		}
		lead.Status = dto.Status;
		if (!string.IsNullOrWhiteSpace(dto.Notes))
		{
			lead.Notes = (string.IsNullOrWhiteSpace(lead.Notes) ? dto.Notes : (lead.Notes + " | " + dto.Notes));
		}
		lead.UpdatedAt = DateTime.UtcNow;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			status = lead.Status,
			message = "Lead status updated to '" + lead.Status + "'."
		});
	}

	[HttpDelete("leads/{id}")]
	public async Task<IActionResult> DeleteLead(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("ManageLeads", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Lead lead = await db.Leads.FindAsync(id);
		if (lead == null)
		{
			return NotFound(new
			{
				message = "Lead not found."
			});
		}
		lead.Status = "Archived";
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Lead archived successfully (preserved for audit history)."
		});
	}
}
