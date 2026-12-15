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
public class TeamAndStaffController : TenantControllerBase
{
	public TeamAndStaffController(
		ITenantDbContextFactory tenantFactory,
		MasterCrmDbContext masterContext,
		IAuditService auditService,
		ISubscriptionEntitlementService entitlements,
		UserManager<IdentityUser> userManager)
		: base(tenantFactory, masterContext, auditService, entitlements, userManager)
	{
	}

	[HttpGet("employees")]
	public async Task<IActionResult> GetEmployees([FromQuery] bool includeInactive = false, [FromQuery] int? branchId = null)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		try
		{
			await EnsureTenantSchemaAsync(db, companyId);
			int? scopedBranchId = await ResolveTenantBranchScopeAsync(db, branchId);
			IQueryable<Employee> query = db.Employees.Include((Employee e) => e.Branch).AsNoTracking().AsQueryable();
			if (scopedBranchId.HasValue)
			{
				query = query.Where((Employee e) => e.BranchId == scopedBranchId.Value);
			}
			if (!includeInactive)
			{
				query = query.Where((Employee e) => e.IsActive);
			}
			return Ok(await (from e in query
				orderby e.IsActive descending, e.EmployeeName
				select new
				{
					EmployeeId = e.EmployeeId,
					EmployeeCode = e.EmployeeCode,
					EmployeeName = e.EmployeeName,
					FullName = e.EmployeeName,
					ContactNumber = e.ContactNumber,
					PhoneNumber = e.ContactNumber,
					Position = e.Position,
					BranchId = e.BranchId,
					BranchName = ((e.Branch != null) ? e.Branch.BranchName : ""),
					IsActive = e.IsActive,
					AssignedBookings = db.Bookings.Count((Booking b) => b.EmployeeId == (int?)e.EmployeeId),
					CreatedAt = e.CreatedAt
				}).ToListAsync());
		}
		finally
		{
			if (db != null)
			{
				((IDisposable)db).Dispose();
			}
		}
	}

	[HttpPost("employees")]
	public async Task<IActionResult> CreateEmployee([FromBody] EmployeeDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.EmployeeName))
		{
			return BadRequest(new
			{
				message = "Staff name is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		await EnsureTenantSchemaAsync(db, companyId);
		int? empBranchId = await ResolveTenantBranchScopeAsync(db, dto.BranchId);
		if (!empBranchId.HasValue) empBranchId = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.BranchId).Select(b => (int?)b.BranchId).FirstOrDefaultAsync();
		if (empBranchId.HasValue && empBranchId.Value <= 0) empBranchId = null;
		string code = dto.EmployeeCode;
		if (string.IsNullOrWhiteSpace(code))
		{
			code = await GenerateUniqueCodeAsync(db.Employees.Select((Employee e) => e.EmployeeCode), "EMP-");
		}
		Employee employee = new Employee
		{
			EmployeeCode = code,
			EmployeeName = dto.EmployeeName.Trim(),
			ContactNumber = (dto.ContactNumber?.Trim() ?? string.Empty),
			Position = (string.IsNullOrWhiteSpace(dto.Position) ? "Carwash Specialist" : dto.Position.Trim()),
			BranchId = empBranchId,
			IsActive = true,
			CreatedAt = DateTime.UtcNow
		};
		db.Employees.Add(employee);
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			employeeId = employee.EmployeeId,
			employeeCode = employee.EmployeeCode,
			message = "Staff member added successfully."
		});
	}

	[HttpPut("employees/{id}")]
	public async Task<IActionResult> UpdateEmployee(int id, [FromBody] EmployeeDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.EmployeeName))
		{
			return BadRequest(new
			{
				message = "Staff name is required."
			});
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Employee employee = await db.Employees.FindAsync(id);
		if (employee == null)
		{
			return NotFound(new
			{
				message = "Staff member not found."
			});
		}
		employee.EmployeeName = dto.EmployeeName.Trim();
		employee.ContactNumber = dto.ContactNumber?.Trim() ?? string.Empty;
		employee.Position = (string.IsNullOrWhiteSpace(dto.Position) ? "Carwash Specialist" : dto.Position.Trim());
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Staff member updated successfully."
		});
	}

	[HttpPut("employees/{id}/toggle-status")]
	public async Task<IActionResult> ToggleEmployeeStatus(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Employee employee = await db.Employees.FindAsync(id);
		if (employee == null)
		{
			return NotFound(new
			{
				message = "Staff member not found."
			});
		}
		employee.IsActive = !employee.IsActive;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			isActive = employee.IsActive,
			message = "Staff member " + (employee.IsActive ? "activated" : "deactivated") + " successfully."
		});
	}

	[HttpDelete("employees/{id}")]
	public async Task<IActionResult> DeleteEmployee(int id)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin", "Manager");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		int companyId = access.CompanyId;
		using TenantCrmDbContext db = await _tenantFactory.CreateDbContextAsync(companyId);
		Employee employee = await db.Employees.FindAsync(id);
		if (employee == null)
		{
			return NotFound(new
			{
				message = "Staff member not found."
			});
		}
		// Preserve historical Booking.EmployeeId so Staff Productivity BI stays accurate
		employee.IsActive = false;
		await db.SaveChangesAsync();
		return Ok(new
		{
			success = true,
			message = "Staff member archived (marked Inactive) to preserve booking and CRM history."
		});
	}


	[HttpGet("team-accounts")]
	public async Task<IActionResult> GetTeamAccounts()
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		string companyIdStr = access.CompanyId.ToString();
		List<string> userIds = await (from c in _masterContext.UserClaims
			where c.ClaimType == "CompanyId" && c.ClaimValue == companyIdStr
			select c.UserId).Distinct().ToListAsync();
		List<IdentityUser> users = await (from identityUser in _masterContext.Users
			where userIds.Contains(identityUser.Id)
			orderby identityUser.Email
			select identityUser).ToListAsync();
		List<object> list = new List<object>();
		foreach (IdentityUser u in users)
		{
			IList<string> roles = await _userManager.GetRolesAsync(u);
			if (!roles.Contains("SuperAdmin"))
			{
				string primaryRole;
				if (roles.Contains("TenantAdmin") || roles.Contains("Admin"))
				{
					primaryRole = "TenantAdmin";
				}
				else
				{
					primaryRole = (roles.Contains("Manager") ? "Manager" : "Staff");
				}
				IList<Claim> uClaims = await _userManager.GetClaimsAsync(u);
				string uBranch = uClaims.FirstOrDefault((Claim c) => c.Type == "BranchName")?.Value ?? (primaryRole == "TenantAdmin" ? "All Branches" : "-");
				list.Add(new
				{
					userId = u.Id,
					email = (u.Email ?? u.UserName ?? ""),
					role = primaryRole,
					branchName = uBranch,
					isLocked = (u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow)
				});
			}
		}
		return Ok(list);
	}

	[HttpPost("team-accounts")]
	public async Task<IActionResult> CreateTeamAccount([FromBody] CreateTeamAccountDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.Email) || !dto.Email.Contains('@'))
		{
			return BadRequest(new
			{
				message = "A valid email address is required."
			});
		}
		if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
		{
			return BadRequest(new
			{
				message = "Password must be at least 6 characters."
			});
		}
		string targetRole = dto.Role?.Trim() ?? "Staff";
		if (!targetRole.Equals("Manager", StringComparison.OrdinalIgnoreCase) && !targetRole.Equals("Staff", StringComparison.OrdinalIgnoreCase))
		{
			return BadRequest(new
			{
				message = "Only Manager or Staff login accounts can be created from Team & Staff."
			});
		}
		targetRole = (targetRole.Equals("Manager", StringComparison.OrdinalIgnoreCase) ? "Manager" : "Staff");
		string email = dto.Email.Trim();
		if (await _userManager.FindByEmailAsync(email) != null)
		{
			return BadRequest(new
			{
				message = "An account with email '" + email + "' already exists."
			});
		}
		Company comp = await _masterContext.Companies.FindAsync(access.CompanyId);
		if (comp == null)
		{
			return BadRequest(new
			{
				message = "Company profile not found."
			});
		}
		IdentityUser user = new IdentityUser
		{
			UserName = email,
			Email = email,
			EmailConfirmed = true
		};
		IdentityResult createRes = await _userManager.CreateAsync(user, dto.Password);
		if (!createRes.Succeeded)
		{
			return BadRequest(new
			{
				message = string.Join("; ", createRes.Errors.Select((IdentityError e) => e.Description))
			});
		}
		await _userManager.AddToRoleAsync(user, targetRole);
		List<Claim> newClaims = new List<Claim>
		{
			new Claim("CompanyId", comp.CompanyId.ToString()),
			new Claim("CompanyCode", comp.CompanyCode),
			new Claim("CompanyName", comp.CompanyName)
		};
		string assignedBranchLabel = "";
		if ((dto.BranchId.HasValue && dto.BranchId.Value > 0) || !string.IsNullOrWhiteSpace(dto.BranchName))
		{
			using TenantCrmDbContext tdb = await _tenantFactory.CreateDbContextAsync(access.CompanyId);
			Branch matchedBr = null;
			if (dto.BranchId.HasValue && dto.BranchId.Value > 0)
				matchedBr = await tdb.Branches.AsNoTracking().FirstOrDefaultAsync((Branch b) => b.BranchId == dto.BranchId.Value && b.IsActive);
			else if (!string.IsNullOrWhiteSpace(dto.BranchName))
			{
				string bn = dto.BranchName.Trim();
				matchedBr = await tdb.Branches.AsNoTracking().FirstOrDefaultAsync((Branch b) => b.IsActive && b.BranchName == bn);
			}
			if (matchedBr != null)
			{
				newClaims.Add(new Claim("BranchId", matchedBr.BranchId.ToString()));
				newClaims.Add(new Claim("BranchName", matchedBr.BranchName));
				assignedBranchLabel = " (" + matchedBr.BranchName + ")";
			}
			else if (!string.IsNullOrWhiteSpace(dto.BranchName))
			{
				newClaims.Add(new Claim("BranchName", dto.BranchName.Trim()));
				assignedBranchLabel = " (" + dto.BranchName.Trim() + ")";
			}
		}
		await _userManager.AddClaimsAsync(user, newClaims);
		return Ok(new
		{
			success = true,
			userId = user.Id,
			email = email,
			role = targetRole,
			message = targetRole + " login account '" + email + "'" + assignedBranchLabel + " created successfully."
		});
	}

	[HttpPost("team-accounts/reset-password")]
	public async Task<IActionResult> ResetTeamAccountPassword([FromBody] ResetTeamPasswordDto dto)
	{
		TenantAccessResult access = await ValidateAccessAsync("TeamStaff", "TenantAdmin", "Admin");
		if (!access.IsAuthorized)
		{
			return access.ErrorResult;
		}
		if (string.IsNullOrWhiteSpace(dto.UserId))
		{
			return BadRequest(new
			{
				message = "User ID is required."
			});
		}
		if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 6)
		{
			return BadRequest(new
			{
				message = "New password must be at least 6 characters."
			});
		}
		string companyIdStr = access.CompanyId.ToString();
		if (!(await _masterContext.UserClaims.AnyAsync((IdentityUserClaim<string> c) => c.UserId == dto.UserId && c.ClaimType == "CompanyId" && c.ClaimValue == companyIdStr)))
		{
			return StatusCode(403, new
			{
				message = "Access denied: Account does not belong to your tenant company."
			});
		}
		IdentityUser user = await _userManager.FindByIdAsync(dto.UserId);
		if (user == null)
		{
			return NotFound(new
			{
				message = "Account not found."
			});
		}
		if ((await _userManager.GetRolesAsync(user)).Contains("SuperAdmin"))
		{
			return StatusCode(403, new
			{
				message = "SuperAdmin passwords cannot be changed from tenant console."
			});
		}
		string token = await _userManager.GeneratePasswordResetTokenAsync(user);
		IdentityResult resetRes = await _userManager.ResetPasswordAsync(user, token, dto.NewPassword);
		if (!resetRes.Succeeded)
		{
			return BadRequest(new
			{
				message = string.Join("; ", resetRes.Errors.Select((IdentityError e) => e.Description))
			});
		}
		user.LockoutEnd = null;
		user.AccessFailedCount = 0;
		await _userManager.UpdateAsync(user);
		return Ok(new
		{
			success = true,
			message = "Password reset successfully for " + user.Email + "."
		});
	}

}