using System.Drawing;

namespace Carwash.Desktop.UI
{
    public static class UITheme
    {
        // Primary Brand Colors (Burgundy / Maroon, White, Light Gray, Gold Accents)
        public static readonly Color PrimaryBurgundy = Color.FromArgb(107, 23, 36);   // #6B1724 (Deep Maroon Burgundy)
        public static readonly Color DarkBurgundy = Color.FromArgb(74, 14, 24);       // #4A0E18 (Rich Dark Burgundy)
        public static readonly Color AccentRed = Color.FromArgb(163, 35, 55);         // #A32337 (Vibrant Burgundy Accent)
        public static readonly Color GoldAccent = Color.FromArgb(212, 175, 55);       // #D4AF37 (Metallic Gold)
        public static readonly Color GoldSoft = Color.FromArgb(250, 243, 224);        // #FAF3E0 (Soft Warm Gold Tint)

        // Neutral & Background Colors
        public static readonly Color LightBg = Color.FromArgb(246, 248, 250);         // #F6F8FA (Crisp Light Gray)
        public static readonly Color SurfaceBg = Color.FromArgb(244, 246, 250);       // #F4F6FA (Subtle Cool Canvas)
        public static readonly Color CardBg = Color.White;
        public static readonly Color CardHoverBg = Color.FromArgb(253, 249, 250);     // #FDF9FA (Soft Hover Surface)
        public static readonly Color BorderColor = Color.FromArgb(226, 232, 240);     // #E2E8F0 (Subtle Slate Border)
        public static readonly Color SoftBorder = Color.FromArgb(229, 234, 242);      // #E5EAF2 (Refined Card Border)
        public static readonly Color HeaderTintBg = Color.FromArgb(250, 246, 247);    // #FAF6F7 (Grid Header Tint)
        public static readonly Color SidebarHover = Color.FromArgb(92, 20, 32);       // #5C1420
        public static readonly Color SidebarActive = Color.FromArgb(62, 11, 20);      // #3E0B14
        public static readonly Color MutedRose = Color.FromArgb(245, 232, 235);       // #F5E8EB (Selection Highlight)
        public static readonly Color TextDark = Color.FromArgb(30, 41, 59);           // #1E293B (Dark Navy/Slate Text)
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);       // #64748B (Slate Gray Text)

        // Semantic Status Colors
        public static readonly Color SuccessGreen = Color.FromArgb(22, 163, 74);      // #16A34A (Verified Green)
        public static readonly Color WarningAmber = Color.FromArgb(217, 119, 6);      // #D97706 (Warning Amber)
        public static readonly Color DangerRed = Color.FromArgb(220, 38, 38);         // #DC2626 (Danger Red)
        public static readonly Color InfoBlue = Color.FromArgb(37, 99, 235);          // #2563EB (Information Blue)

        // Soft Pill Background Colors
        public static readonly Color SuccessSoft = Color.FromArgb(226, 248, 235);
        public static readonly Color WarningSoft = Color.FromArgb(254, 243, 199);
        public static readonly Color DangerSoft = Color.FromArgb(254, 226, 226);
        public static readonly Color InfoSoft = Color.FromArgb(219, 234, 254);
        public static readonly Color GoldPillBg = Color.FromArgb(254, 247, 220);
        public static readonly Color NeutralSoft = Color.FromArgb(241, 245, 249);

        // Typography
        public static readonly Font HeaderFont = new("Segoe UI", 16, FontStyle.Bold);
        public static readonly Font SubHeaderFont = new("Segoe UI", 12, FontStyle.Bold);
        public static readonly Font SectionFont = new("Segoe UI", 11, FontStyle.Bold);
        public static readonly Font BodyFont = new("Segoe UI", 10, FontStyle.Regular);
        public static readonly Font BoldBodyFont = new("Segoe UI", 10, FontStyle.Bold);
        public static readonly Font SmallFont = new("Segoe UI", 9, FontStyle.Regular);
        public static readonly Font BoldSmallFont = new("Segoe UI", 9, FontStyle.Bold);
        public static readonly Font KpiNumeralFont = new("Segoe UI", 21, FontStyle.Bold);
        public static readonly Font BadgeFont = new("Segoe UI", 8.5f, FontStyle.Bold);
        public static readonly Font SidebarSectionFont = new("Segoe UI", 7.8f, FontStyle.Bold);
    }
}
