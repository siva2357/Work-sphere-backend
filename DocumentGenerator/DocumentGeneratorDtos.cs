namespace WorkSphere.API.DocumentGenerator
{
    public class DocumentTemplateInfoDto
    {
        public string Code { get; set; } = string.Empty;
        public string Module { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string DefaultTitle { get; set; } = string.Empty;
        public string Category { get; set; } = "Employment";
        public string CategoryLabel { get; set; } = "Employment Letter";
        public string Badge { get; set; } = "Verified";
        public string BadgeType { get; set; } = "emerald";
        public string Description { get; set; } = string.Empty;
    }

    public class CompensationLineItemDto
    {
        public string Label { get; set; } = string.Empty;
        public string Frequency { get; set; } = "Annual";
        public decimal Amount { get; set; }
    }

    public class GenerateDocumentRequestDto
    {
        /// <summary>
        /// Work-Sphere document code from Document-generator/src/helpers/documentCodes.js:
        /// WS-OL, WS-HL, WS-RL, WS-PL, WS-EL, WS-PAY, WS-LTR
        /// </summary>
        public string DocumentCode { get; set; } = WorkSphereDocumentCodes.OfferLetter;

        /// <summary>
        /// Target employee code (e.g. "SUBK-IT-005"). Optional if generating for an external candidate offer letter.
        /// </summary>
        public string? EmployeeCode { get; set; }

        /// <summary>
        /// Optional external candidate / recipient override (useful for pre-joining Offer Letters).
        /// </summary>
        public string? RecipientName { get; set; }
        public string? RecipientEmail { get; set; }
        public string? RecipientAddress { get; set; }

        /// <summary>
        /// Custom title or subject shown on the document and saved in EmployeeDocuments.
        /// </summary>
        public string? Title { get; set; }
        public string? Subject { get; set; }
        public string? Description { get; set; }
        public string? Currency { get; set; } = "INR";

        // Dates
        public string? IssueDate { get; set; }
        public string? EffectiveDate { get; set; }
        public string? ValidUntil { get; set; }
        public string? StartDate { get; set; }
        public string? ResignationDate { get; set; }
        public string? LastWorkingDay { get; set; }
        public int? NoticePeriodDays { get; set; }

        // Compensation / Hike / Promotion fields
        public decimal? CurrentCtc { get; set; }
        public decimal? RevisedCtc { get; set; }
        public decimal? HikePercentage { get; set; }
        public string? NewDesignation { get; set; }
        public string? NewLevel { get; set; }
        public string? NewDepartment { get; set; }
        public List<CompensationLineItemDto>? CompensationBreakdown { get; set; }

        // Payslip fields
        public string? PayPeriod { get; set; }
        public int? PaidDays { get; set; }
        public int? LopDays { get; set; }

        // Narrative / Bullet points
        public string? Intro { get; set; }
        public List<string>? Paragraphs { get; set; }
        public List<string>? BulletPoints { get; set; }
        public string? Remarks { get; set; }

        // Signatory overrides (auto-filled from Company Main HR if omitted)
        public string? SignatoryName { get; set; }
        public string? SignatoryRole { get; set; }

        /// <summary>
        /// When true (default), persists an EmployeeDocumentRecord in PostgreSQL so it appears in the employee's My Documents page.
        /// </summary>
        public bool SaveToEmployeeDocuments { get; set; } = true;
    }

    public class GeneratedDocumentResultDto
    {
        public string DocumentRecordCode { get; set; } = string.Empty;
        public string TemplateCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string CategoryLabel { get; set; } = string.Empty;
        public string EmployeeCode { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string IssueDate { get; set; } = string.Empty;
        public string FileSize { get; set; } = string.Empty;
        public string FileFormat { get; set; } = "PDF";
        public string DownloadUrl { get; set; } = string.Empty;
        public string Badge { get; set; } = string.Empty;
        public string BadgeType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
