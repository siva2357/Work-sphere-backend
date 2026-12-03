using WorkSphere.API.Models;

namespace WorkSphere.API.DocumentGenerator
{
    /// <summary>
    /// Builds template-specific JSON payloads for Work-Sphere (WS-*) templates in Document-generator.
    /// Automatically hydrates live organization, employee, reporting manager, and payroll data from PostgreSQL.
    /// </summary>
    public static class WorkSphereDocumentPayloadBuilder
    {
        public static Dictionary<string, object?> BuildPayload(
            string wsCode,
            string referenceNumber,
            GenerateDocumentRequestDto req,
            Employee? employee,
            Company? company,
            Employee? manager,
            MonthlyPayrollSlip? latestSlip)
        {
            var code = WorkSphereDocumentCodes.Normalize(wsCode);
            var templateInfo = WorkSphereDocumentCodes.Find(code)
                ?? throw new InvalidOperationException($"Unsupported Work-Sphere document code '{wsCode}'.");

            var companyName = company?.Name ?? "Sub-K IMPACT Solutions Ltd.";
            var companyAddress = company?.Headquarters ?? "Hyderabad, Telangana, India";
            var companyEmail = company?.MainHrEmail ?? "hr@subk.co.in";

            var empName = !string.IsNullOrWhiteSpace(req.RecipientName)
                ? req.RecipientName.Trim()
                : employee?.FullName ?? "Employee";
            var empCode = employee?.EmployeeCode ?? req.EmployeeCode ?? "N/A";
            var empEmail = !string.IsNullOrWhiteSpace(req.RecipientEmail)
                ? req.RecipientEmail.Trim()
                : employee?.Email ?? string.Empty;
            var empDesignation = employee?.JobTitle ?? employee?.Designation?.Title ?? "Team Member";
            var empDepartment = employee?.Department?.Name ?? "General Operations";
            var empLevel = employee?.OrganizationalLevel?.Code ?? "L8";
            var empLocation = !string.IsNullOrWhiteSpace(req.RecipientAddress)
                ? req.RecipientAddress.Trim()
                : employee?.WorkLocation ?? companyAddress;
            var joiningDate = (employee?.JoinedAt ?? DateTime.UtcNow).ToString("yyyy-MM-dd");
            var managerName = manager?.FullName ?? "Reporting Manager";

            var issueDate = !string.IsNullOrWhiteSpace(req.IssueDate)
                ? req.IssueDate
                : DateTime.UtcNow.ToString("yyyy-MM-dd");
            var effectiveDate = !string.IsNullOrWhiteSpace(req.EffectiveDate)
                ? req.EffectiveDate
                : DateTime.UtcNow.AddMonths(1).ToString("yyyy-MM-dd");
            var currency = string.IsNullOrWhiteSpace(req.Currency) ? "INR" : req.Currency.Trim().ToUpperInvariant();

            var signatoryName = !string.IsNullOrWhiteSpace(req.SignatoryName)
                ? req.SignatoryName.Trim()
                : (!string.IsNullOrWhiteSpace(company?.MainHrName) ? company!.MainHrName : "Chief Human Resources Officer");
            var signatoryRole = !string.IsNullOrWhiteSpace(req.SignatoryRole)
                ? req.SignatoryRole.Trim()
                : "Head of People Operations";

            var companyObj = new Dictionary<string, object?>
            {
                ["name"] = companyName,
                ["address"] = companyAddress,
                ["email"] = companyEmail
            };

            var signatoryObj = new Dictionary<string, object?>
            {
                ["name"] = signatoryName,
                ["role"] = signatoryRole
            };

            return code switch
            {
                WorkSphereDocumentCodes.OfferLetter => BuildOfferLetterPayload(
                    referenceNumber, issueDate, currency, req, templateInfo,
                    companyObj, signatoryObj, empName, empEmail, empLocation,
                    empDesignation, empDepartment, managerName, employee?.EmploymentType ?? "Full-Time"),

                WorkSphereDocumentCodes.HikeLetter => BuildHikeLetterPayload(
                    referenceNumber, issueDate, effectiveDate, currency, req, templateInfo,
                    companyObj, signatoryObj, empName, empCode, empDesignation, empDepartment),

                WorkSphereDocumentCodes.ResignationLetter => BuildResignationLetterPayload(
                    referenceNumber, issueDate, req, templateInfo,
                    companyObj, signatoryObj, empName, empCode, empDesignation,
                    empDepartment, empEmail, joiningDate, managerName, empLocation),

                WorkSphereDocumentCodes.PromotionLetter => BuildPromotionLetterPayload(
                    referenceNumber, issueDate, effectiveDate, currency, req, templateInfo,
                    companyObj, signatoryObj, empName, empCode, empDesignation, empLevel, empDepartment),

                WorkSphereDocumentCodes.ExperienceLetter => BuildExperienceLetterPayload(
                    referenceNumber, issueDate, joiningDate, req, templateInfo,
                    companyObj, signatoryObj, empName, empCode, empDesignation, empDepartment),

                WorkSphereDocumentCodes.Payslip => BuildPayslipPayload(
                    referenceNumber, issueDate, currency, req,
                    companyObj, empName, empCode, empDesignation, empDepartment, latestSlip),

                _ => BuildOfficialLetterPayload(
                    referenceNumber, issueDate, req, templateInfo,
                    companyName, companyAddress, companyEmail, signatoryObj,
                    empName, empCode, empDesignation, empLocation)
            };
        }

        private static Dictionary<string, object?> BuildOfferLetterPayload(
            string refNo, string issueDate, string currency, GenerateDocumentRequestDto req,
            DocumentTemplateInfoDto info, Dictionary<string, object?> company, Dictionary<string, object?> signatory,
            string candidateName, string candidateEmail, string candidateAddress,
            string roleTitle, string department, string managerName, string employmentType)
        {
            var totalCtc = req.RevisedCtc ?? req.CurrentCtc ?? 1200000m;
            var compensation = (req.CompensationBreakdown != null && req.CompensationBreakdown.Count > 0)
                ? req.CompensationBreakdown.Select(c => new Dictionary<string, object?>
                {
                    ["label"] = c.Label,
                    ["frequency"] = c.Frequency,
                    ["amount"] = c.Amount
                }).ToList()
                : BuildDefaultCtcBreakdown(totalCtc);

            var benefits = (req.BulletPoints != null && req.BulletPoints.Count > 0)
                ? req.BulletPoints
                : new List<string>
                {
                    "Comprehensive group health insurance covering employee and dependents from day one.",
                    "24 days of paid annual leave plus statutory public holidays.",
                    "Annual professional learning, certification, and wellness allowance."
                };

            return new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle,
                ["docBadge"] = info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["validUntil"] = !string.IsNullOrWhiteSpace(req.ValidUntil)
                    ? req.ValidUntil
                    : DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd"),
                ["currency"] = currency,
                ["company"] = company,
                ["candidate"] = new Dictionary<string, object?>
                {
                    ["name"] = candidateName,
                    ["address"] = candidateAddress,
                    ["email"] = candidateEmail
                },
                ["intro"] = !string.IsNullOrWhiteSpace(req.Intro)
                    ? req.Intro
                    : "Your background, skills, and achievements stood out during our evaluation, and we are excited to welcome you to our team.",
                ["role"] = new Dictionary<string, object?>
                {
                    ["title"] = !string.IsNullOrWhiteSpace(req.NewDesignation) ? req.NewDesignation : roleTitle,
                    ["department"] = !string.IsNullOrWhiteSpace(req.NewDepartment) ? req.NewDepartment : department,
                    ["startDate"] = !string.IsNullOrWhiteSpace(req.StartDate)
                        ? req.StartDate
                        : (!string.IsNullOrWhiteSpace(req.EffectiveDate) ? req.EffectiveDate : DateTime.UtcNow.AddDays(14).ToString("yyyy-MM-dd")),
                    ["location"] = candidateAddress,
                    ["manager"] = managerName,
                    ["employmentType"] = employmentType
                },
                ["compensation"] = compensation,
                ["totalAnnualCompensation"] = totalCtc,
                ["benefits"] = benefits,
                ["signatory"] = signatory
            };
        }

        private static Dictionary<string, object?> BuildHikeLetterPayload(
            string refNo, string issueDate, string effectiveDate, string currency, GenerateDocumentRequestDto req,
            DocumentTemplateInfoDto info, Dictionary<string, object?> company, Dictionary<string, object?> signatory,
            string empName, string empCode, string empDesignation, string empDepartment)
        {
            var currentCtc = req.CurrentCtc ?? 1000000m;
            decimal revisedCtc;
            decimal hikePct;

            if (req.RevisedCtc.HasValue && req.RevisedCtc.Value > 0)
            {
                revisedCtc = req.RevisedCtc.Value;
                hikePct = req.HikePercentage
                    ?? (currentCtc > 0 ? Math.Round(((revisedCtc - currentCtc) / currentCtc) * 100m, 1) : 0m);
            }
            else
            {
                hikePct = req.HikePercentage ?? 15m;
                revisedCtc = Math.Round(currentCtc * (1m + hikePct / 100m), 0);
            }

            var breakdown = (req.CompensationBreakdown != null && req.CompensationBreakdown.Count > 0)
                ? req.CompensationBreakdown.Select(c => new Dictionary<string, object?>
                {
                    ["label"] = c.Label,
                    ["frequency"] = c.Frequency,
                    ["amount"] = c.Amount
                }).ToList()
                : BuildDefaultCtcBreakdown(revisedCtc);

            var highlights = (req.BulletPoints != null && req.BulletPoints.Count > 0)
                ? req.BulletPoints
                : new List<string>
                {
                    "Recognized for consistent delivery, ownership, and cross-team collaboration.",
                    $"Revised annual compensation will reflect from the payroll cycle starting {effectiveDate}."
                };

            return new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle,
                ["docBadge"] = info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["effectiveDate"] = effectiveDate,
                ["currency"] = currency,
                ["company"] = company,
                ["employee"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["id"] = empCode,
                    ["designation"] = empDesignation,
                    ["department"] = empDepartment
                },
                ["currentCtc"] = currentCtc,
                ["revisedCtc"] = revisedCtc,
                ["hikePercentage"] = hikePct,
                ["intro"] = req.Intro ?? req.Remarks ?? string.Empty,
                ["compensation"] = breakdown,
                ["highlights"] = highlights,
                ["signatory"] = signatory
            };
        }

        private static Dictionary<string, object?> BuildResignationLetterPayload(
            string refNo, string issueDate, GenerateDocumentRequestDto req,
            DocumentTemplateInfoDto info, Dictionary<string, object?> company, Dictionary<string, object?> signatory,
            string empName, string empCode, string empDesignation, string empDepartment,
            string empEmail, string joiningDate, string managerName, string location)
        {
            var resignationDate = !string.IsNullOrWhiteSpace(req.ResignationDate)
                ? req.ResignationDate
                : DateTime.UtcNow.ToString("yyyy-MM-dd");
            var noticeDays = req.NoticePeriodDays ?? 60;
            var lastWorkingDay = !string.IsNullOrWhiteSpace(req.LastWorkingDay)
                ? req.LastWorkingDay
                : DateTime.UtcNow.AddDays(noticeDays).ToString("yyyy-MM-dd");

            var paragraphs = (req.Paragraphs != null && req.Paragraphs.Count > 0)
                ? req.Paragraphs
                : new List<string>
                {
                    !string.IsNullOrWhiteSpace(req.Remarks)
                        ? req.Remarks
                        : $"We appreciate your contributions to the {empDepartment} team during your tenure and request your cooperation in completing knowledge transfer prior to your relieving date."
                };

            var clearanceItems = (req.BulletPoints != null && req.BulletPoints.Count > 0)
                ? req.BulletPoints
                : new List<string>
                {
                    "Complete project handover and documentation sign-off with your reporting manager.",
                    "Return all company-issued laptops, access cards, and IT assets before the last working day.",
                    "Full and Final (FnF) settlement will be processed within 30 working days upon clearance completion."
                };

            return new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle,
                ["subject"] = !string.IsNullOrWhiteSpace(req.Subject) ? req.Subject : info.DefaultTitle,
                ["docBadge"] = info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["resignationDate"] = resignationDate,
                ["lastWorkingDay"] = lastWorkingDay,
                ["noticePeriodDays"] = noticeDays,
                ["company"] = company,
                ["employee"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["id"] = empCode,
                    ["designation"] = empDesignation,
                    ["department"] = empDepartment,
                    ["email"] = empEmail,
                    ["joiningDate"] = joiningDate,
                    ["manager"] = managerName,
                    ["location"] = location
                },
                ["paragraphs"] = paragraphs,
                ["clearanceItems"] = clearanceItems,
                ["signatory"] = signatory
            };
        }

        private static Dictionary<string, object?> BuildPromotionLetterPayload(
            string refNo, string issueDate, string effectiveDate, string currency, GenerateDocumentRequestDto req,
            DocumentTemplateInfoDto info, Dictionary<string, object?> company, Dictionary<string, object?> signatory,
            string empName, string empCode, string empDesignation, string empLevel, string empDepartment)
        {
            var responsibilities = (req.BulletPoints != null && req.BulletPoints.Count > 0)
                ? req.BulletPoints
                : new List<string>
                {
                    "Drive higher technical and operational ownership within your department.",
                    "Mentor team members and contribute to strategic initiatives and quality excellence."
                };

            var promoObj = new Dictionary<string, object?>
            {
                ["newDesignation"] = !string.IsNullOrWhiteSpace(req.NewDesignation) ? req.NewDesignation : $"Senior {empDesignation}",
                ["newLevel"] = !string.IsNullOrWhiteSpace(req.NewLevel) ? req.NewLevel : empLevel,
                ["newDepartment"] = !string.IsNullOrWhiteSpace(req.NewDepartment) ? req.NewDepartment : empDepartment
            };

            if (req.CurrentCtc.HasValue) promoObj["currentCtc"] = req.CurrentCtc.Value;
            if (req.RevisedCtc.HasValue) promoObj["revisedCtc"] = req.RevisedCtc.Value;

            return new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle,
                ["docBadge"] = info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["effectiveDate"] = effectiveDate,
                ["currency"] = currency,
                ["company"] = company,
                ["employee"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["id"] = empCode,
                    ["designation"] = empDesignation,
                    ["level"] = empLevel,
                    ["department"] = empDepartment
                },
                ["promotion"] = promoObj,
                ["intro"] = req.Intro ?? req.Remarks ?? "This promotion reflects your consistent performance, ownership, and leadership potential.",
                ["responsibilities"] = responsibilities,
                ["signatory"] = signatory
            };
        }

        private static Dictionary<string, object?> BuildExperienceLetterPayload(
            string refNo, string issueDate, string joiningDate, GenerateDocumentRequestDto req,
            DocumentTemplateInfoDto info, Dictionary<string, object?> company, Dictionary<string, object?> signatory,
            string empName, string empCode, string empDesignation, string empDepartment)
        {
            return new Dictionary<string, object?>
            {
                ["title"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle,
                ["docBadge"] = info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["joiningDate"] = !string.IsNullOrWhiteSpace(req.StartDate) ? req.StartDate : joiningDate,
                ["relievingDate"] = !string.IsNullOrWhiteSpace(req.LastWorkingDay)
                    ? req.LastWorkingDay
                    : DateTime.UtcNow.ToString("yyyy-MM-dd"),
                ["company"] = company,
                ["employee"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["id"] = empCode,
                    ["designation"] = empDesignation,
                    ["department"] = empDepartment
                },
                ["paragraphs"] = req.Paragraphs ?? new List<string>(),
                ["signatory"] = signatory
            };
        }

        private static Dictionary<string, object?> BuildPayslipPayload(
            string refNo, string issueDate, string currency, GenerateDocumentRequestDto req,
            Dictionary<string, object?> company, string empName, string empCode,
            string empDesignation, string empDepartment, MonthlyPayrollSlip? slip)
        {
            var payPeriod = !string.IsNullOrWhiteSpace(req.PayPeriod)
                ? req.PayPeriod
                : (slip?.Month ?? DateTime.UtcNow.ToString("MMMM yyyy"));

            var basic = slip?.BasicSalary ?? Math.Round((req.CurrentCtc ?? 1200000m) / 12m * 0.50m, 2);
            var hra = slip?.Hra ?? Math.Round(basic * 0.50m, 2);
            var special = slip?.SpecialAllowance ?? Math.Round(basic * 0.35m, 2);
            var conveyance = slip?.Conveyance ?? Math.Round(basic * 0.10m, 2);
            var medical = slip?.MedicalAllowance ?? Math.Round(basic * 0.05m, 2);

            var epf = slip?.EpfDeduction ?? Math.Round(basic * 0.12m, 2);
            var pt = slip?.ProfessionalTax ?? 200m;
            var tds = slip?.TdsDeduction ?? Math.Round((basic + hra + special) * 0.08m, 2);
            var insurance = slip?.InsuranceDeduction ?? 1200m;

            return new Dictionary<string, object?>
            {
                ["referenceNumber"] = refNo,
                ["payPeriod"] = payPeriod,
                ["payDate"] = slip?.PayDate ?? issueDate,
                ["currency"] = currency,
                ["company"] = company,
                ["employee"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["id"] = empCode,
                    ["designation"] = empDesignation,
                    ["department"] = empDepartment,
                    ["bankAccount"] = "XXXX-XXXX-4821"
                },
                ["attendance"] = new Dictionary<string, object?>
                {
                    ["paidDays"] = req.PaidDays ?? 30,
                    ["lopDays"] = req.LopDays ?? 0
                },
                ["earnings"] = new List<Dictionary<string, object?>>
                {
                    new() { ["label"] = "Basic Salary", ["amount"] = basic },
                    new() { ["label"] = "House Rent Allowance (HRA)", ["amount"] = hra },
                    new() { ["label"] = "Special Allowance", ["amount"] = special },
                    new() { ["label"] = "Conveyance Allowance", ["amount"] = conveyance },
                    new() { ["label"] = "Medical Allowance", ["amount"] = medical }
                },
                ["deductions"] = new List<Dictionary<string, object?>>
                {
                    new() { ["label"] = "Employee Provident Fund (EPF)", ["amount"] = epf },
                    new() { ["label"] = "Professional Tax", ["amount"] = pt },
                    new() { ["label"] = "Income Tax (TDS)", ["amount"] = tds },
                    new() { ["label"] = "Group Health Insurance", ["amount"] = insurance }
                },
                ["note"] = "This is a system-generated payslip from Work Sphere and does not require a physical signature."
            };
        }

        private static Dictionary<string, object?> BuildOfficialLetterPayload(
            string refNo, string issueDate, GenerateDocumentRequestDto req, DocumentTemplateInfoDto info,
            string companyName, string companyAddress, string companyEmail, Dictionary<string, object?> signatory,
            string empName, string empCode, string empDesignation, string empLocation)
        {
            var paragraphs = (req.Paragraphs != null && req.Paragraphs.Count > 0)
                ? req.Paragraphs
                : new List<string>
                {
                    !string.IsNullOrWhiteSpace(req.Intro)
                        ? req.Intro
                        : (!string.IsNullOrWhiteSpace(req.Description)
                            ? req.Description
                            : $"This official letter is issued to {empName} ({empCode}) by {companyName} for official HR record purposes.")
                };

            return new Dictionary<string, object?>
            {
                ["letterType"] = !string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.Badge,
                ["referenceNumber"] = refNo,
                ["date"] = issueDate,
                ["sender"] = new Dictionary<string, object?>
                {
                    ["organization"] = companyName,
                    ["address"] = companyAddress,
                    ["contact"] = companyEmail
                },
                ["recipient"] = new Dictionary<string, object?>
                {
                    ["name"] = empName,
                    ["designation"] = empDesignation,
                    ["employeeId"] = empCode,
                    ["address"] = empLocation
                },
                ["subject"] = !string.IsNullOrWhiteSpace(req.Subject)
                    ? req.Subject
                    : (!string.IsNullOrWhiteSpace(req.Title) ? req.Title : info.DefaultTitle),
                ["salutation"] = $"Dear {empName},",
                ["paragraphs"] = paragraphs,
                ["bulletPoints"] = req.BulletPoints ?? new List<string>(),
                ["closing"] = "Warm regards,",
                ["signatory"] = signatory
            };
        }

        private static List<Dictionary<string, object?>> BuildDefaultCtcBreakdown(decimal totalAnnualCtc)
        {
            var basic = Math.Round(totalAnnualCtc * 0.50m, 0);
            var hra = Math.Round(totalAnnualCtc * 0.25m, 0);
            var special = Math.Round(totalAnnualCtc * 0.15m, 0);
            var bonus = totalAnnualCtc - basic - hra - special;

            return new List<Dictionary<string, object?>>
            {
                new() { ["label"] = "Basic Annual Salary", ["frequency"] = "Annual", ["amount"] = basic },
                new() { ["label"] = "House Rent Allowance (HRA)", ["frequency"] = "Annual", ["amount"] = hra },
                new() { ["label"] = "Special & Flexible Allowance", ["frequency"] = "Annual", ["amount"] = special },
                new() { ["label"] = "Performance Bonus / Variable Pay", ["frequency"] = "Annual", ["amount"] = bonus }
            };
        }
    }
}
