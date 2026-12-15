using System;
using System.Collections.Generic;
using System.Text;

namespace carwash.domain.entities
{
    public class CompanyDatabase
    {
       
        public int CompanyDatabaseID { get; set; }

        public int CompanyId { get; set; }

        public string ServerName { get; set; } = string.Empty;

        public string DatabaseName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public Company? Company { get; set; }
    }
}
