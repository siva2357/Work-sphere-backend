using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.API.Constants;
using WorkSphere.API.Data;
using WorkSphere.API.Models;

namespace WorkSphere.API.DocumentGenerator
{
    /// <summary>
    /// Separate Work-Sphere Document Generator Controller (/api/documents/*).
    /// Connects the Angular frontend and PostgreSQL employee records to the standalone root Document-generator (WS-* codes only).
    /// </summary>
    [ApiController]
    [Route(ApiConstants.Documents.Base)]
    public class DocumentsController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IDocumentGeneratorService _generator;

        public DocumentsController(AppDbContext db, IDocumentGeneratorService generator)
        {
            _db = db;
            _generator = generator;
        }

        /// <summary>
        /// GET /api/documents/templates
        /// Returns ONLY Work-Sphere (WS-*) document templates for the frontend Document Generator.
        /// </summary>
        [HttpGet(ApiConstants.Documents.Templates)]
        public IActionResult GetWorkSphereTemplates()
        {
            return Ok(new
            {
                appCode = WorkSphereDocumentCodes.AppCode,
                appName = "Work Sphere",
                templates = WorkSphereDocumentCodes.Catalog
            });
        }

        /// <summary>
        /// GET /api/documents/all
        /// Lists all generated/issued employee documents across the organization (for HR Document Generator history).
        /// </summary>
        [HttpGet(ApiConstants.Documents.All)]
        public async Task<IActionResult> GetAllGeneratedDocuments(
            [FromQuery] string? employeeCode = null,
            [FromQuery] string? category = null)
        {
            var query = _db.EmployeeDocuments
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.Department)
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.Designation)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(employeeCode) && !employeeCode.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var codeUpper = employeeCode.Trim().ToUpper();
                query = query.Where(d => d.Employee != null && d.Employee.EmployeeCode == codeUpper);
            }

            if (!string.IsNullOrWhiteSpace(category) && !category.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var catLower = category.Trim().ToLower();
                query = query.Where(d => d.Category.ToLower() == catLower);
            }

            var docs = await query
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();

            var items = docs.Select(d => new
            {
                id = d.DocumentCode,
                documentCode = d.DocumentCode,
                title = d.Title,
                category = d.Category,
                categoryLabel = d.CategoryLabel,
                issueDate = d.IssueDate,
                fileSize = d.FileSize,
                fileFormat = d.FileFormat,
                badge = d.Badge ?? "Verified",
                badgeType = d.BadgeType ?? "emerald",
                description = d.Description,
                fileUrl = $"/api/documents/download/{d.DocumentCode}",
                employeeCode = d.Employee?.EmployeeCode ?? "ALL",
                employeeName = d.Employee?.FullName ?? "All Employees",
                department = d.Employee?.Department?.Name ?? "Organization",
                designation = d.Employee?.JobTitle ?? d.Employee?.Designation?.Title ?? string.Empty,
                createdAt = d.CreatedAt
            });

            return Ok(items);
        }

        /// <summary>
        /// POST /api/documents/preview
        /// Renders live HTML preview via the standalone Document-generator using WS-* templates.
        /// </summary>
        [HttpPost(ApiConstants.Documents.Preview)]
        public async Task<IActionResult> PreviewDocument([FromBody] GenerateDocumentRequestDto dto, CancellationToken ct)
        {
            if (!WorkSphereDocumentCodes.IsValidWorkSphereCode(dto.DocumentCode))
            {
                return BadRequest(new
                {
                    message = $"Invalid Work-Sphere document code '{dto.DocumentCode}'. Allowed codes: {string.Join(", ", WorkSphereDocumentCodes.Catalog.Select(c => c.Code))}"
                });
            }

            var (employee, company, manager, latestSlip) = await ResolveEmployeeContextAsync(dto.EmployeeCode, ct);
            var previewRef = $"{WorkSphereDocumentCodes.Normalize(dto.DocumentCode)}-{DateTime.UtcNow:yyyy}-PREVIEW";

            var payload = WorkSphereDocumentPayloadBuilder.BuildPayload(
                dto.DocumentCode, previewRef, dto, employee, company, manager, latestSlip);

            var html = await _generator.RenderHtmlPreviewAsync(dto.DocumentCode, payload, ct);

            return Ok(new
            {
                code = WorkSphereDocumentCodes.Normalize(dto.DocumentCode),
                referenceNumber = previewRef,
                html
            });
        }

        /// <summary>
        /// POST /api/documents/generate
        /// Generates a real PDF via Document-generator, caches it on disk, optionally saves it to EmployeeDocuments DB,
        /// and returns document metadata + download URL.
        /// </summary>
        [HttpPost(ApiConstants.Documents.Generate)]
        public async Task<IActionResult> GenerateDocument([FromBody] GenerateDocumentRequestDto dto, CancellationToken ct)
        {
            var templateInfo = WorkSphereDocumentCodes.Find(dto.DocumentCode);
            if (templateInfo == null || !WorkSphereDocumentCodes.IsValidWorkSphereCode(dto.DocumentCode))
            {
                return BadRequest(new
                {
                    message = $"Invalid Work-Sphere document code '{dto.DocumentCode}'. Only WS-* codes are supported."
                });
            }

            var (employee, company, manager, latestSlip) = await ResolveEmployeeContextAsync(dto.EmployeeCode, ct);
            if (!string.IsNullOrWhiteSpace(dto.EmployeeCode) && employee == null)
            {
                return NotFound(new { message = $"Employee '{dto.EmployeeCode}' not found." });
            }

            var nextSeq = await _db.EmployeeDocuments.CountAsync(ct) + 1;
            var shortSuffix = templateInfo.Code.Replace("WS-", string.Empty);
            var docRecordCode = $"WS-{shortSuffix}-{DateTime.UtcNow:yyyy}-{nextSeq:D3}";

            // Ensure uniqueness even after deletions
            while (await _db.EmployeeDocuments.AnyAsync(d => d.DocumentCode == docRecordCode, ct))
            {
                nextSeq++;
                docRecordCode = $"WS-{shortSuffix}-{DateTime.UtcNow:yyyy}-{nextSeq:D3}";
            }

            var payload = WorkSphereDocumentPayloadBuilder.BuildPayload(
                templateInfo.Code, docRecordCode, dto, employee, company, manager, latestSlip);

            var (pdfBytes, _) = await _generator.GeneratePdfAsync(templateInfo.Code, docRecordCode, payload, ct);
            var fileSizeFormatted = FormatFileSize(pdfBytes.Length);
            var title = !string.IsNullOrWhiteSpace(dto.Title)
                ? dto.Title.Trim()
                : $"{templateInfo.DisplayName} — {employee?.FullName ?? dto.RecipientName ?? "Employee"}";
            var issueDateFormatted = !string.IsNullOrWhiteSpace(dto.IssueDate) && DateTime.TryParse(dto.IssueDate, out var parsedDate)
                ? parsedDate.ToString("dd MMM yyyy")
                : DateTime.UtcNow.ToString("dd MMM yyyy");
            var description = !string.IsNullOrWhiteSpace(dto.Description)
                ? dto.Description.Trim()
                : templateInfo.Description;
            var downloadUrl = $"/api/documents/download/{docRecordCode}";

            if (dto.SaveToEmployeeDocuments)
            {
                var record = new EmployeeDocumentRecord
                {
                    DocumentCode = docRecordCode,
                    EmployeeId = employee?.Id,
                    Title = title,
                    Category = templateInfo.Category,
                    CategoryLabel = templateInfo.CategoryLabel,
                    IssueDate = issueDateFormatted,
                    FileSize = fileSizeFormatted,
                    FileFormat = "PDF",
                    Badge = templateInfo.Code,
                    BadgeType = templateInfo.BadgeType,
                    Description = description,
                    FileUrl = downloadUrl,
                    CreatedAt = DateTime.UtcNow
                };

                _db.EmployeeDocuments.Add(record);
                await _db.SaveChangesAsync(ct);
            }

            return Ok(new
            {
                message = $"{templateInfo.DisplayName} ({docRecordCode}) generated successfully.",
                document = new GeneratedDocumentResultDto
                {
                    DocumentRecordCode = docRecordCode,
                    TemplateCode = templateInfo.Code,
                    Title = title,
                    Category = templateInfo.Category,
                    CategoryLabel = templateInfo.CategoryLabel,
                    EmployeeCode = employee?.EmployeeCode ?? "EXTERNAL",
                    EmployeeName = employee?.FullName ?? dto.RecipientName ?? "Candidate",
                    IssueDate = issueDateFormatted,
                    FileSize = fileSizeFormatted,
                    FileFormat = "PDF",
                    DownloadUrl = downloadUrl,
                    Badge = templateInfo.Code,
                    BadgeType = templateInfo.BadgeType,
                    Description = description
                }
            });
        }

        /// <summary>
        /// GET /api/documents/download/{documentCode}
        /// Streams the real PDF file. If the PDF is missing on disk for an existing DB record, regenerates it seamlessly via Document-generator.
        /// </summary>
        [HttpGet(ApiConstants.Documents.Download)]
        public async Task<IActionResult> DownloadDocument(string documentCode, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(documentCode))
                return BadRequest(new { message = "Document code is required." });

            var filePath = _generator.GetStorageFilePath(documentCode);
            var record = await _db.EmployeeDocuments
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.Department)
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.Designation)
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.OrganizationalLevel)
                .Include(d => d.Employee)
                    .ThenInclude(e => e!.Company)
                .FirstOrDefaultAsync(d => d.DocumentCode == documentCode, ct);

            byte[] pdfBytes;
            if (System.IO.File.Exists(filePath))
            {
                pdfBytes = await System.IO.File.ReadAllBytesAsync(filePath, ct);
            }
            else if (record != null)
            {
                // Auto-regenerate on-the-fly from DB metadata for previously created or seeded documents
                var wsCode = InferWorkSphereCode(record);
                var company = record.Employee?.Company ?? await _db.Companies.FirstOrDefaultAsync(ct);
                Employee? manager = null;
                MonthlyPayrollSlip? latestSlip = null;

                if (record.Employee != null)
                {
                    manager = await _db.ReportingRelationships
                        .Include(r => r.Manager)
                        .Where(r => r.EmployeeId == record.Employee.Id && r.IsActive)
                        .OrderByDescending(r => r.IsPrimary)
                        .Select(r => r.Manager)
                        .FirstOrDefaultAsync(ct);

                    latestSlip = await _db.MonthlyPayrollSlips
                        .Where(p => p.EmployeeId == record.Employee.Id)
                        .OrderByDescending(p => p.Id)
                        .FirstOrDefaultAsync(ct);
                }

                var fallbackReq = new GenerateDocumentRequestDto
                {
                    DocumentCode = wsCode,
                    EmployeeCode = record.Employee?.EmployeeCode,
                    Title = record.Title,
                    Subject = record.Title,
                    Description = record.Description,
                    IssueDate = record.IssueDate
                };

                var payload = WorkSphereDocumentPayloadBuilder.BuildPayload(
                    wsCode, record.DocumentCode, fallbackReq, record.Employee, company, manager, latestSlip);

                (pdfBytes, _) = await _generator.GeneratePdfAsync(wsCode, record.DocumentCode, payload, ct);
            }
            else
            {
                return NotFound(new { message = $"Document '{documentCode}' not found." });
            }

            var downloadName = $"{documentCode}.pdf";
            return File(pdfBytes, "application/pdf", downloadName);
        }

        /// <summary>
        /// DELETE /api/documents/{documentCode}
        /// Removes an issued document record and its cached PDF.
        /// </summary>
        [HttpDelete(ApiConstants.Documents.ByCode)]
        public async Task<IActionResult> DeleteDocument(string documentCode, CancellationToken ct)
        {
            var record = await _db.EmployeeDocuments.FirstOrDefaultAsync(d => d.DocumentCode == documentCode, ct);
            if (record == null)
                return NotFound(new { message = $"Document '{documentCode}' not found." });

            _db.EmployeeDocuments.Remove(record);
            await _db.SaveChangesAsync(ct);

            var filePath = _generator.GetStorageFilePath(documentCode);
            if (System.IO.File.Exists(filePath))
            {
                try { System.IO.File.Delete(filePath); } catch { }
            }

            return Ok(new { message = $"Document '{documentCode}' deleted successfully." });
        }

        private async Task<(Employee? Employee, Company? Company, Employee? Manager, MonthlyPayrollSlip? LatestSlip)> ResolveEmployeeContextAsync(
            string? employeeCode, CancellationToken ct)
        {
            Employee? employee = null;
            Employee? manager = null;
            MonthlyPayrollSlip? latestSlip = null;

            if (!string.IsNullOrWhiteSpace(employeeCode))
            {
                var codeUpper = employeeCode.Trim().ToUpper();
                employee = await _db.Employees
                    .Include(e => e.Company)
                    .Include(e => e.Department)
                    .Include(e => e.Designation)
                    .Include(e => e.OrganizationalLevel)
                    .FirstOrDefaultAsync(e => e.EmployeeCode == codeUpper, ct);

                if (employee != null)
                {
                    manager = await _db.ReportingRelationships
                        .Include(r => r.Manager)
                        .Where(r => r.EmployeeId == employee.Id && r.IsActive)
                        .OrderByDescending(r => r.IsPrimary)
                        .Select(r => r.Manager)
                        .FirstOrDefaultAsync(ct);

                    latestSlip = await _db.MonthlyPayrollSlips
                        .Where(p => p.EmployeeId == employee.Id)
                        .OrderByDescending(p => p.Id)
                        .FirstOrDefaultAsync(ct);
                }
            }

            var company = employee?.Company ?? await _db.Companies.FirstOrDefaultAsync(ct);
            return (employee, company, manager, latestSlip);
        }

        private static string InferWorkSphereCode(EmployeeDocumentRecord record)
        {
            if (WorkSphereDocumentCodes.IsValidWorkSphereCode(record.Badge))
                return WorkSphereDocumentCodes.Normalize(record.Badge);

            var title = (record.Title ?? string.Empty).ToLowerInvariant();
            if (title.Contains("offer")) return WorkSphereDocumentCodes.OfferLetter;
            if (title.Contains("hike") || title.Contains("appraisal") || title.Contains("revision")) return WorkSphereDocumentCodes.HikeLetter;
            if (title.Contains("resign") || title.Contains("relieving")) return WorkSphereDocumentCodes.ResignationLetter;
            if (title.Contains("promot")) return WorkSphereDocumentCodes.PromotionLetter;
            if (title.Contains("experience") || title.Contains("service")) return WorkSphereDocumentCodes.ExperienceLetter;
            if (title.Contains("payslip") || title.Contains("salary slip")) return WorkSphereDocumentCodes.Payslip;
            return WorkSphereDocumentCodes.OfficialLetter;
        }

        private static string FormatFileSize(int bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            var kb = bytes / 1024.0;
            if (kb < 1024) return $"{kb:F1} KB";
            return $"{kb / 1024.0:F2} MB";
        }
    }
}
