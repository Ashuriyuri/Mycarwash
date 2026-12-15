using System;

namespace carwash.domain.entities
{
    public class TermsAcceptance
    {
        public int Id { get; set; }
        public int TermsId { get; set; }
        public TermsAndConditions? Terms { get; set; }

        public int CompanyId { get; set; }
        public Company? Company { get; set; }

        public string AcceptedByUserId { get; set; } = string.Empty;
        public DateTime AcceptedAt { get; set; } = DateTime.UtcNow;
        public string AcceptanceStatus { get; set; } = "Accepted"; // Accepted, Rejected
        public string? IpAddress { get; set; }
    }
}
