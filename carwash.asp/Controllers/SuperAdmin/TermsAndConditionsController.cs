using carwash.asp.Controllers.Auth;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using carwash.asp.DTOs.SuperAdmin;
using carwash.domain.entities;
using carwash.infrastructure.Data;
using carwash.infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carwash.asp.Controllers.SuperAdmin
{
    [ApiController]
    [Route("api/superadmin/terms")]
    [Authorize(Roles = AuthController.SuperAdminRoleName)]
    [Tags("Super Admin - Terms and Conditions")]
    public class TermsAndConditionsController : ControllerBase
    {
        private readonly MasterCrmDbContext _context;
        private readonly IAuditService _auditService;

        public TermsAndConditionsController(MasterCrmDbContext context, IAuditService auditService)
        {
            _context = context;
            _auditService = auditService;
        }

        private string GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "SuperAdmin";
        private string GetUserEmail() => User.FindFirstValue(ClaimTypes.Email) ?? "SuperAdmin";
        private string GetClientIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";

        [HttpGet]
        public async Task<IActionResult> GetTerms()
        {
            var terms = await _context.TermsAndConditions
                .Include(t => t.Acceptances)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            return Ok(terms.Select(t => new
            {
                t.Id,
                t.Title,
                t.Version,
                t.Status,
                t.Content,
                t.EffectiveDate,
                t.PublishedDate,
                t.CreatedAt,
                t.CreatedByUserId,
                TotalAcceptances = t.Acceptances.Count
            }));
        }

        [HttpPost]
        public async Task<IActionResult> CreateTerms([FromBody] CreateTermsRequestDto request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var terms = new TermsAndConditions
            {
                Title = request.Title.Trim(),
                Content = request.Content,
                Version = request.Version.Trim(),
                Status = "Draft",
                EffectiveDate = request.EffectiveDate,
                CreatedByUserId = GetUserEmail(),
                CreatedAt = DateTime.UtcNow
            };

            _context.TermsAndConditions.Add(terms);
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Terms Draft Created",
                $"TermsAndConditions/{terms.Id}",
                "Success",
                $"Created draft terms v{terms.Version}",
                GetClientIp());

            return Ok(terms);
        }

        [HttpPut("{id}/publish")]
        public async Task<IActionResult> PublishTerms(int id)
        {
            var term = await _context.TermsAndConditions.FindAsync(id);
            if (term == null) return NotFound(new { message = "Terms record not found." });

            // Archive any currently published terms to preserve version history
            var existingPublished = await _context.TermsAndConditions
                .Where(t => t.Status == "Published" && t.Id != id)
                .ToListAsync();

            foreach (var t in existingPublished)
            {
                t.Status = "Archived";
            }

            term.Status = "Published";
            term.PublishedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await _auditService.LogActionAsync(
                GetUserId(),
                GetUserEmail(),
                "Terms Published",
                $"TermsAndConditions/{term.Id}",
                "Success",
                $"Published Terms & Conditions version {term.Version}",
                GetClientIp());

            return Ok(new { message = $"Terms v{term.Version} published successfully." });
        }

        [HttpGet("{id}/acceptances")]
        public async Task<IActionResult> GetAcceptances(int id)
        {
            var acceptances = await _context.TermsAcceptances
                .Include(a => a.Company)
                .Where(a => a.TermsId == id)
                .OrderByDescending(a => a.AcceptedAt)
                .Select(a => new
                {
                    a.Id,
                    a.CompanyId,
                    CompanyName = a.Company != null ? a.Company.CompanyName : "Unknown",
                    a.AcceptedByUserId,
                    a.AcceptedAt,
                    a.AcceptanceStatus,
                    a.IpAddress
                })
                .ToListAsync();

            return Ok(acceptances);
        }
    }
}
