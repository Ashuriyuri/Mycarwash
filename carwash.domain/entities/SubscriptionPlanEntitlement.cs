using System;
using System.Collections.Generic;

namespace carwash.domain.entities
{
    public static class CrmModuleKeys
    {
        public const string Dashboard = "Dashboard";
        public const string Bookings = "Bookings";
        public const string ServicePackages = "ServicePackages";
        public const string CustomerRecords = "CustomerRecords";
        public const string CustomerFeedback = "CustomerFeedback";
        public const string TeamStaff = "TeamStaff";
        public const string ManageLeads = "ManageLeads";
        public const string ActivitiesFollowUps = "ActivitiesFollowUps";
        public const string PromotionOffers = "PromotionOffers";
        public const string BIAnalytics = "BIAnalytics";
        public const string MultiBranch = "MultiBranch";

        public static (string Key, string Name, bool BasicEnabled, bool PlatinumEnabled, bool GoldEnabled)[] GetDefaultDefinitions() =>
            new[]
            {
                (Dashboard, "Dashboard", true, true, true),
                (Bookings, "Bookings & Wash Queue", true, true, true),
                (ServicePackages, "Service Packages", true, true, true),
                (CustomerRecords, "Customer Records", true, true, true),
                (CustomerFeedback, "Customer Feedback", true, true, true),
                (TeamStaff, "Team & Staff", true, true, true),
                (ManageLeads, "Manage Leads", false, true, true),
                (ActivitiesFollowUps, "Activities & Follow-ups", false, true, true),
                (PromotionOffers, "Promotion Offers", false, true, true),
                (BIAnalytics, "Business Intelligence", false, true, true),
                (MultiBranch, "Multi-Branch Management (Up to 3 Branches)", false, false, true)
            };

        public static List<string> ExpandDisplayModules(IEnumerable<SubscriptionPlanEntitlement>? entitlements, string planCode)
        {
            var enabledKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entitlements != null)
            {
                foreach (var e in entitlements)
                {
                    if (e.IsEnabled && !string.IsNullOrWhiteSpace(e.ModuleKey))
                    {
                        enabledKeys.Add(e.ModuleKey);
                    }
                }
            }

            if (enabledKeys.Count == 0)
            {
                bool isGold = planCode.Equals("GOLD", StringComparison.OrdinalIgnoreCase);
                bool isPlat = planCode.Equals("PLATINUM", StringComparison.OrdinalIgnoreCase)
                    || planCode.Equals("PREMIUM", StringComparison.OrdinalIgnoreCase);

                foreach (var def in GetDefaultDefinitions())
                {
                    if (isGold ? def.GoldEnabled : (isPlat ? def.PlatinumEnabled : def.BasicEnabled))
                    {
                        enabledKeys.Add(def.Key);
                    }
                }
            }

            var list = new List<string>();
            if (enabledKeys.Contains(Dashboard)) list.Add("Dashboard");
            if (enabledKeys.Contains(Bookings)) list.Add("Bookings & Wash Queue");
            if (enabledKeys.Contains(ServicePackages)) list.Add("Service Packages");
            if (enabledKeys.Contains(CustomerRecords)) list.Add("Customer Records");
            if (enabledKeys.Contains(CustomerFeedback)) list.Add("Customer Feedback");
            if (enabledKeys.Contains(TeamStaff)) list.Add("Team & Staff");
            if (enabledKeys.Contains(ManageLeads)) list.Add("Manage Leads");
            if (enabledKeys.Contains(ActivitiesFollowUps)) list.Add("Activities & Follow-ups");
            if (enabledKeys.Contains(PromotionOffers)) list.Add("Promotion Offers");
            if (enabledKeys.Contains(BIAnalytics))
            {
                list.AddRange(new[]
                {
                    "KPI Dashboard",
                    "Six Significant Graphs",
                    "BI Reports",
                    "BI Actions",
                    "Customer Retentions"
                });
            }
            if (planCode.Equals("GOLD", StringComparison.OrdinalIgnoreCase))
            {
                list.Add("Multi-Branch Management");
            }
            return list;
        }
    }

    public class SubscriptionPlanEntitlement
    {
        public int Id { get; set; }
        public int SubscriptionPlanId { get; set; }
        public SubscriptionPlan? SubscriptionPlan { get; set; }
        public string ModuleKey { get; set; } = string.Empty;
        public string ModuleName { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
