
using System;
using System.Collections.Generic;
using System.Text;

namespace carwash.domain.entities
{
    public class Company
    {
        public int CompanyId { get; set; }

        public string CompanyCode { get; set; } = string.Empty;

        public string CompanyName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public string? CompanyType { get; set; }

        public string? BusinessEmail { get; set; }

        public string? ContactNumber { get; set; }

        public string? BusinessAddress { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<Device> Devices { get; set; } = new List<Device>();
    }
}
