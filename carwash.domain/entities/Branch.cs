using System;

namespace carwash.domain.entities
{
    public class Branch
    {
        public int BranchId { get; set; }
            public string BranchName { get; set; } = string.Empty;
        public string BranchAddress { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
