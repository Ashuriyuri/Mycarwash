using System;
using System.Collections.Generic;

namespace carwash.domain.entities
{
    public class TermsAndConditions
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string Version { get; set; } = "1.0";
        public string Status { get; set; } = "Draft"; // Draft, Published, Archived
        public DateTime EffectiveDate { get; set; } = DateTime.UtcNow;
        public DateTime? PublishedDate { get; set; }
        public string CreatedByUserId { get; set; } = "SuperAdmin";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<TermsAcceptance> Acceptances { get; set; } = new List<TermsAcceptance>();
    }
}
