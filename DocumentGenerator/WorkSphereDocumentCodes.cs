namespace WorkSphere.API.DocumentGenerator
{
    /// <summary>
    /// Work-Sphere ONLY Document Code Catalog.
    /// Maps strictly to the "WS-*" codes registered in root Document-generator/src/helpers/documentCodes.js.
    /// Never mixes with Talent Hub (TH-*) or Course Hub (CH-*) codes.
    /// </summary>
    public static class WorkSphereDocumentCodes
    {
        public const string AppCode = "WS";

        public const string OfferLetter = "WS-OL";
        public const string HikeLetter = "WS-HL";
        public const string ResignationLetter = "WS-RL";
        public const string PromotionLetter = "WS-PL";
        public const string ExperienceLetter = "WS-EL";
        public const string Payslip = "WS-PAY";
        public const string OfficialLetter = "WS-LTR";

        public static readonly IReadOnlyList<DocumentTemplateInfoDto> Catalog = new List<DocumentTemplateInfoDto>
        {
            new()
            {
                Code = OfferLetter,
                Module = "work-sphere/offer-letter",
                DisplayName = "Offer Letter",
                DefaultTitle = "Offer of Employment",
                Category = "Employment",
                CategoryLabel = "Employment Letter",
                Badge = "Offer Letter",
                BadgeType = "emerald",
                Description = "Formal employment offer letter with compensation breakdown, benefits, and acceptance signature block."
            },
            new()
            {
                Code = HikeLetter,
                Module = "work-sphere/hike-letter",
                DisplayName = "Salary Hike / Appraisal Letter",
                DefaultTitle = "Annual Appraisal & Compensation Revision Letter",
                Category = "Compensation",
                CategoryLabel = "Hike & Compensation",
                Badge = "Hike Letter",
                BadgeType = "primary",
                Description = "Annual appraisal and compensation revision letter comparing previous vs. revised CTC and hike percentage."
            },
            new()
            {
                Code = ResignationLetter,
                Module = "work-sphere/resignation-letter",
                DisplayName = "Resignation Acceptance & Relieving Letter",
                DefaultTitle = "Acceptance of Resignation & Relieving Confirmation",
                Category = "Separation",
                CategoryLabel = "Separation & Relieving",
                Badge = "Resignation & Relieving",
                BadgeType = "warning",
                Description = "Formal resignation acceptance, notice period confirmation, last working day, and exit clearance checklist."
            },
            new()
            {
                Code = PromotionLetter,
                Module = "work-sphere/promotion-letter",
                DisplayName = "Promotion Letter",
                DefaultTitle = "Letter of Promotion",
                Category = "Employment",
                CategoryLabel = "Employment Letter",
                Badge = "Promotion",
                BadgeType = "emerald",
                Description = "Official role elevation letter showing previous vs. new designation, organizational level, and compensation."
            },
            new()
            {
                Code = ExperienceLetter,
                Module = "work-sphere/experience-letter",
                DisplayName = "Experience Certificate",
                DefaultTitle = "Experience & Service Certificate",
                Category = "Separation",
                CategoryLabel = "Separation & Relieving",
                Badge = "Experience Cert",
                BadgeType = "secondary",
                Description = "Official service tenure and employment verification certificate for relieving or former employees."
            },
            new()
            {
                Code = Payslip,
                Module = "work-sphere/payslip",
                DisplayName = "Monthly Payslip",
                DefaultTitle = "Monthly Salary Payslip",
                Category = "Compensation",
                CategoryLabel = "Hike & Compensation",
                Badge = "Payslip",
                BadgeType = "primary",
                Description = "Itemized monthly employee salary slip with earnings, statutory deductions, and net payable banner."
            },
            new()
            {
                Code = OfficialLetter,
                Module = "work-sphere/letters",
                DisplayName = "General Official HR Letter",
                DefaultTitle = "Official HR Communication",
                Category = "Policy",
                CategoryLabel = "Official Letter",
                Badge = "Official Letter",
                BadgeType = "secondary",
                Description = "Flexible official HR communication letter (confirmation, transfer, warning, address proof, or custom notice)."
            }
        };

        public static string Normalize(string? code)
        {
            if (string.IsNullOrWhiteSpace(code)) return string.Empty;
            return code.Trim().ToUpperInvariant().Replace('_', '-').Replace(' ', '-');
        }

        public static DocumentTemplateInfoDto? Find(string? code)
        {
            var normalized = Normalize(code);
            return Catalog.FirstOrDefault(c => c.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsValidWorkSphereCode(string? code)
        {
            var normalized = Normalize(code);
            return normalized.StartsWith("WS-", StringComparison.OrdinalIgnoreCase) && Find(normalized) != null;
        }
    }
}
