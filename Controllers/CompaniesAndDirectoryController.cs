using System.IO;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.API.Constants;
using WorkSphere.API.Data;
using WorkSphere.API.DTOs;
using WorkSphere.API.Models;

namespace WorkSphere.API.Controllers
{
    [ApiController]
    [Route(ApiConstants.Companies.Base)]
    public class CompaniesAndDirectoryController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly PasswordHasher<Employee> _passwordHasher = new();

        public CompaniesAndDirectoryController(AppDbContext db)
        {
            _db = db;
        }

        // =========================================================================
        // 1. COMPANIES (External Main Website Company Fetch & Registration)
        // =========================================================================

        /// <summary>
        /// Fetches all companies registered on the platform (simulating the External Main Website company feed).
        /// Returns the 2 dummy companies (CMP-001: WorkSphere Technologies, CMP-002: NexaCloud Enterprise)
        /// and their Main HR Administrator accounts.
        /// </summary>
        [HttpGet(ApiConstants.Companies.GetAll)]
        public async Task<IActionResult> GetCompanies()
        {
            var companies = await _db.Companies
                .Include(c => c.Employees)
                .OrderBy(c => c.CompanyCode)
                .ToListAsync();

            return Ok(new
            {
                platformAccessFlow = new
                {
                    step1 = "Company registers on the External Main Website (e.g., CMP-001 or CMP-002).",
                    step2 = "Platform automatically provisions the Company's Main HR Administrator account (H1 - CHRO / Main HR).",
                    step3 = "Only Main HR logs in and adds employees inside the HR Employee Directory (/api/companies/{companyCode}/directory/employees) with their Department, Level (L1-L10 / H1-H6), and System Role.",
                    step4 = "Individual employees can then log into Work-Sphere (/api/auth/login) with their assigned company access and permissions."
                },
                totalCompanies = companies.Count,
                companies = companies.Select(c =>
                {
                    var mainHr = c.Employees.FirstOrDefault(e => e.IsMainHr);
                    return new
                    {
                        c.Id,
                        c.CompanyCode,
                        c.ExternalRegistrationId,
                        c.Name,
                        c.Domain,
                        c.Industry,
                        c.CompanySize,
                        c.Headquarters,
                        c.ExternalWebsiteUrl,
                        c.RegistrationSource,
                        c.SubscriptionPlan,
                        c.IsActive,
                        registeredAt = c.RegisteredAt.ToString("dd MMM yyyy"),
                        mainHrAccess = new
                        {
                            employeeId = mainHr?.Id ?? c.MainHrEmployeeId,
                            employeeCode = mainHr?.EmployeeCode ?? "EMP-006",
                            fullName = mainHr?.FullName ?? c.MainHrName,
                            email = mainHr?.Email ?? c.MainHrEmail,
                            portalType = "hr",
                            level = "H1 (Main HR / CHRO)",
                            canCreateEmployeesInDirectory = true
                        },
                        stats = new
                        {
                            totalEmployees = c.Employees.Count,
                            hrPortalUsers = c.Employees.Count(e => e.PortalType == PortalTypes.Hr),
                            employeePortalUsers = c.Employees.Count(e => e.PortalType == PortalTypes.Employee)
                        }
                    };
                })
            });
        }

        /// <summary>
        /// Fetches a single company by companyCode (e.g. CMP-001 or CMP-002) with its Main HR details.
        /// </summary>
        [HttpGet(ApiConstants.Companies.GetByCode)]
        public async Task<IActionResult> GetCompanyByCode(string companyCode)
        {
            var company = await _db.Companies
                .Include(c => c.Employees)
                    .ThenInclude(e => e.Department)
                .Include(c => c.Employees)
                    .ThenInclude(e => e.Designation)
                .Include(c => c.Employees)
                    .ThenInclude(e => e.OrganizationalLevel)
                .FirstOrDefaultAsync(c => c.CompanyCode == companyCode.ToUpper());

            if (company == null)
                return NotFound(new { message = $"Company '{companyCode}' not found." });

            var mainHrUsers = company.Employees
                .Where(e => e.IsMainHr)
                .Select(e => new
                {
                    e.EmployeeCode,
                    e.FullName,
                    e.Email,
                    designation = e.Designation?.Title,
                    level = e.OrganizationalLevel?.Code,
                    e.IsMainHr
                });

            return Ok(new
            {
                company.Id,
                company.CompanyCode,
                company.ExternalRegistrationId,
                company.Name,
                company.Domain,
                company.Industry,
                company.CompanySize,
                company.Headquarters,
                company.ExternalWebsiteUrl,
                company.RegistrationSource,
                company.SubscriptionPlan,
                mainHrUsers,
                totalEmployees = company.Employees.Count
            });
        }

        /// <summary>
        /// Simulates the External Main Website registering a new company and provisioning its Main HR Account.
        /// </summary>
        [HttpPost(ApiConstants.Companies.ExternalRegister)]
        public async Task<IActionResult> RegisterCompanyFromExternalWebsite([FromBody] ExternalCompanyRegistrationDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Domain) || string.IsNullOrWhiteSpace(dto.MainHrEmail))
            {
                return BadRequest(new { message = "Company Name, Domain, and MainHrEmail are required." });
            }

            var normalizedDomain = dto.Domain.Trim().ToLowerInvariant();
            if (await _db.Companies.AnyAsync(c => c.Domain.ToLower() == normalizedDomain))
            {
                return Conflict(new { message = $"A company with domain '{normalizedDomain}' is already registered." });
            }

            var normalizedHrEmail = dto.MainHrEmail.Trim().ToLowerInvariant();
            if (await _db.Employees.AnyAsync(e => e.Email.ToLower() == normalizedHrEmail))
            {
                return Conflict(new { message = $"An account with email '{normalizedHrEmail}' already exists." });
            }

            var count = await _db.Companies.CountAsync();
            var companyCode = $"CMP-{(count + 1):D3}";
            var extRegId = $"EXT-REG-2026-{(count + 1):D3}";

            var company = new Company
            {
                CompanyCode = companyCode,
                ExternalRegistrationId = extRegId,
                Name = dto.Name.Trim(),
                Domain = normalizedDomain,
                Industry = dto.Industry,
                CompanySize = dto.CompanySize,
                Headquarters = dto.Headquarters,
                ExternalWebsiteUrl = $"https://worksphere.com/companies/{normalizedDomain.Replace('.', '-')}",
                RegistrationSource = "EXTERNAL_MAIN_WEBSITE",
                SubscriptionPlan = dto.SubscriptionPlan,
                MainHrEmail = normalizedHrEmail,
                MainHrName = dto.MainHrFullName.Trim(),
                IsActive = true,
                RegisteredAt = DateTime.UtcNow
            };

            _db.Companies.Add(company);
            await _db.SaveChangesAsync();

            var hrDept = await _db.Departments.FirstOrDefaultAsync(d => d.Code == "HR");
            var l2Level = await _db.OrganizationalLevels.FirstOrDefaultAsync(l => l.Code == "L2");
            var chroRole = await _db.Roles.FirstOrDefaultAsync(r => r.Code == SystemRoleCodes.EmpHrAdmin)
                ?? await _db.Roles.FirstOrDefaultAsync(r => r.Code == SystemRoleCodes.Chro);
            var orgAdminRole = await _db.Roles.FirstOrDefaultAsync(r => r.Code == SystemRoleCodes.EmpOrgAdmin);

            var empCount = await _db.Employees.CountAsync();
            var mainHrEmployee = new Employee
            {
                EmployeeCode = $"{companyCode.Replace("CMP-", "HR-")}-{(empCount + 1):D2}",
                FullName = dto.MainHrFullName.Trim(),
                Email = normalizedHrEmail,
                PortalType = PortalTypes.Hr,
                CompanyId = company.Id,
                IsMainHr = true,
                DepartmentId = hrDept?.Id,
                OrganizationalLevelId = l2Level?.Id,
                JobTitle = "Chief Human Resources Officer",
                Phone = dto.MainHrPhone ?? "+91 98000 00000",
                EmploymentType = "Full-time",
                WorkLocation = dto.Headquarters,
                WorkStatus = "Active"
            };
            mainHrEmployee.PasswordHash = _passwordHasher.HashPassword(mainHrEmployee, dto.MainHrPassword);

            _db.Employees.Add(mainHrEmployee);
            await _db.SaveChangesAsync();

            company.MainHrEmployeeId = mainHrEmployee.Id;

            if (chroRole != null)
            {
                _db.EmployeeRoles.Add(new EmployeeRole
                {
                    EmployeeId = mainHrEmployee.Id,
                    RoleId = chroRole.Id,
                    IsPrimary = true
                });
            }

            if (orgAdminRole != null)
            {
                _db.EmployeeRoles.Add(new EmployeeRole
                {
                    EmployeeId = mainHrEmployee.Id,
                    RoleId = orgAdminRole.Id,
                    IsPrimary = false
                });
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Company '{company.Name}' ({company.CompanyCode}) registered from External Main Website and Main HR account provisioned.",
                company = new
                {
                    company.Id,
                    company.CompanyCode,
                    company.ExternalRegistrationId,
                    company.Name,
                    company.Domain,
                    company.Industry,
                    company.Headquarters,
                    company.SubscriptionPlan
                },
                mainHrAccount = new
                {
                    mainHrEmployee.Id,
                    mainHrEmployee.EmployeeCode,
                    mainHrEmployee.FullName,
                    mainHrEmployee.Email,
                    initialPassword = dto.MainHrPassword,
                    portalType = mainHrEmployee.PortalType,
                    isMainHr = mainHrEmployee.IsMainHr,
                    level = "H1 (CHRO / Main HR)"
                }
            });
        }

        // =========================================================================
        // 2. EMPLOYEE DIRECTORY (Main HR Creates & Manages Company Employees)
        // =========================================================================

        /// <summary>
        /// Lists all employees in the Company's Employee Directory (/hr/employee-directory).
        /// Supports filtering by companyCode (defaults to CMP-001), departmentCode, and status.
        /// </summary>
        [HttpGet(ApiConstants.Companies.CompanyDirectory)]
        [HttpGet(ApiConstants.Companies.EmployeeDirectory)]
        public async Task<IActionResult> GetEmployeeDirectory(
            string? companyCode = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? status = null)
        {
            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies
                .FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);

            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            var query = _db.Employees
                .Include(e => e.Company)
                .Include(e => e.Department)
                .Include(e => e.Designation)
                .Include(e => e.OrganizationalLevel)
                .Include(e => e.EmployeeRoles)
                    .ThenInclude(er => er.Role)
                .Where(e => e.CompanyId == company.Id)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(departmentCode) && !departmentCode.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                var deptCode = departmentCode.ToUpper();
                query = query.Where(e => e.Department != null && (e.Department.Code == deptCode || e.Department.Name.ToLower() == departmentCode.ToLower()));
            }

            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(e => e.WorkStatus.ToLower() == status.ToLower());
            }

            var employees = await query
                .OrderBy(e => e.EmployeeCode)
                .ToListAsync();

            var empIds = employees.Select(e => e.Id).ToList();
            var reportingLinks = await _db.ReportingRelationships
                .Include(r => r.Manager)
                .Where(r => empIds.Contains(r.EmployeeId) && r.IsPrimary && r.IsActive)
                .ToListAsync();

            var directoryRecords = employees.Select(e =>
            {
                var managerLink = reportingLinks.FirstOrDefault(r => r.EmployeeId == e.Id);
                var initials = string.Join("", e.FullName
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Take(2)
                    .Select(s => char.ToUpperInvariant(s[0])));

                return new
                {
                    id = e.EmployeeCode,
                    employeeCode = e.EmployeeCode,
                    name = e.FullName,
                    role = !string.IsNullOrWhiteSpace(e.JobTitle) ? e.JobTitle : (e.Designation?.Title ?? (e.EmployeeRoles.FirstOrDefault(er => er.IsPrimary)?.Role?.Name ?? "Specialist")),
                    jobTitle = e.JobTitle,
                    level = e.OrganizationalLevel?.Code ?? "L8",
                    hierarchyTrack = e.OrganizationalLevel?.HierarchyTrack ?? "Organization",
                    department = e.Department?.Name ?? "IT & Technology",
                    departmentCode = e.Department?.Code ?? "IT",
                    email = e.Email,
                    phone = e.Phone ?? "+91 98450 12345",
                    location = e.WorkLocation,
                    status = e.WorkStatus,
                    joiningDate = e.JoinedAt.ToString("MMM dd, yyyy"),
                    avatar = initials,
                    type = e.EmploymentType,
                    manager = managerLink?.Manager?.FullName ?? (e.IsMainHr ? "CEO / Executive Board" : "Department Head"),
                    portalType = e.PortalType,
                    isMainHr = e.IsMainHr,
                    companyCode = company.CompanyCode,
                    companyName = company.Name,
                    systemRoles = e.EmployeeRoles
                        .Where(er => er.Role != null)
                        .Select(er => er.Role!.Code)
                        .ToList()
                };
            }).ToList();

            return Ok(new
            {
                company = new
                {
                    company.Id,
                    company.CompanyCode,
                    company.Name,
                    company.Domain,
                    company.MainHrEmail,
                    company.MainHrName
                },
                totalEmployees = directoryRecords.Count,
                employees = directoryRecords
            });
        }

        /// <summary>
        /// Main HR Only Action: Creates a new employee inside the Company's Employee Directory (/hr/employee-directory)
        /// and assigns their Department, Organizational Level (L1-L10 or H1-H6), Designation, System Role, and Login Credentials
        /// so the individual employee can log into the platform (/api/auth/login) with their role permissions.
        /// </summary>
        [HttpPost(ApiConstants.Companies.CompanyCreateEmployee)]
        [HttpPost(ApiConstants.Companies.DirectoryCreateEmployee)]
        public async Task<IActionResult> CreateEmployeeByMainHr(
            [FromBody] MainHrCreateEmployeeDto dto,
            string? companyCode = null)
        {
            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies
                .FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);

            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            // Verify that the creator is an authorized Main HR / HR user of this company
            var hrIdentifier = dto.CreatedByHrEmailOrCode.Trim().ToLowerInvariant();
            var creatorHr = await _db.Employees
                .FirstOrDefaultAsync(e =>
                    e.CompanyId == company.Id &&
                    (e.Email.ToLower() == hrIdentifier || e.EmployeeCode.ToLower() == hrIdentifier));

            if (creatorHr == null || (!creatorHr.IsMainHr && creatorHr.PortalType != PortalTypes.Hr))
            {
                return StatusCode(403, new
                {
                    message = $"Access Denied: Only the Company's Main HR or authorized HR Administrator of '{company.Name}' ({company.CompanyCode}) can add employees to the Employee Directory."
                });
            }

            var normalizedEmail = dto.Email.Trim().ToLowerInvariant();
            if (await _db.Employees.AnyAsync(e => e.Email.ToLower() == normalizedEmail))
            {
                return Conflict(new { message = $"An employee with email '{normalizedEmail}' already exists." });
            }

            // Resolve Department (default to IT if not specified or legacy ENG)
            var targetDeptCode = !string.IsNullOrWhiteSpace(dto.DepartmentCode) ? dto.DepartmentCode.Trim() : "IT";
            if (targetDeptCode.Equals("ENG", StringComparison.OrdinalIgnoreCase)) targetDeptCode = "IT";

            var dept = await _db.Departments
                .FirstOrDefaultAsync(d => d.Code.ToLower() == targetDeptCode.ToLower() || d.Name.ToLower() == targetDeptCode.ToLower())
                ?? await _db.Departments.FirstAsync(d => d.Code == "IT");

            // Resolve Organizational Level (default to L8)
            var targetLevelCode = !string.IsNullOrWhiteSpace(dto.LevelCode) ? dto.LevelCode.Trim().ToUpper() : "L8";
            var level = await _db.OrganizationalLevels.FirstOrDefaultAsync(l => l.Code == targetLevelCode)
                ?? await _db.OrganizationalLevels.FirstAsync(l => l.Code == "L8");

            // Resolve System Role (default to EMP_EMPLOYEE or EMP_HR_ADMIN for HR dept)
            var defaultRole = dept.Code == "HR" ? SystemRoleCodes.EmpHrExecutive : SystemRoleCodes.EmpEmployee;
            var targetRoleCode = !string.IsNullOrWhiteSpace(dto.RoleCode) ? dto.RoleCode.Trim().ToUpper() : defaultRole;

            var role = await _db.Roles.FirstOrDefaultAsync(r => r.Code == targetRoleCode)
                ?? await _db.Roles.FirstOrDefaultAsync(r => r.Code == defaultRole)
                ?? await _db.Roles.FirstAsync(r => r.Code == SystemRoleCodes.EmpEmployee);

            var portalType = (targetRoleCode == SystemRoleCodes.EmpHrAdmin || dept.Code == "HR") ? PortalTypes.Hr : PortalTypes.Employee;

            var companyEmpCount = await _db.Employees.CountAsync(e => e.CompanyId == company.Id);
            var prefix = company.CompanyCode == "CMP-002" ? "NX" : "EMP";
            var employeeCode = $"{prefix}-{(companyEmpCount + 1):D3}";

            // Ensure unique employeeCode
            while (await _db.Employees.AnyAsync(e => e.EmployeeCode == employeeCode))
            {
                companyEmpCount++;
                employeeCode = $"{prefix}-{(companyEmpCount + 1):D3}";
            }

            var newEmployee = new Employee
            {
                EmployeeCode = employeeCode,
                FullName = dto.FullName.Trim(),
                Email = normalizedEmail,
                PortalType = portalType,
                CompanyId = company.Id,
                IsMainHr = false,
                DepartmentId = dept.Id,
                OrganizationalLevelId = level.Id,
                JobTitle = !string.IsNullOrWhiteSpace(dto.JobTitle) ? dto.JobTitle.Trim() : dto.DesignationCode,
                Phone = dto.Phone ?? "+91 98450 55667",
                EmploymentType = dto.EmploymentType,
                WorkLocation = dto.WorkLocation,
                WorkStatus = "Active",
                CreatedByEmployeeId = creatorHr.Id,
                JoinedAt = DateTime.UtcNow
            };
            newEmployee.PasswordHash = _passwordHasher.HashPassword(newEmployee, dto.InitialPassword);

            _db.Employees.Add(newEmployee);
            await _db.SaveChangesAsync();

            // Assign System Role so RBAC permissions are active immediately on login
            _db.EmployeeRoles.Add(new EmployeeRole
            {
                EmployeeId = newEmployee.Id,
                RoleId = role.Id,
                IsPrimary = true
            });

            // Assign Reporting Manager if provided
            Employee? manager = null;
            if (!string.IsNullOrWhiteSpace(dto.ManagerEmployeeCode))
            {
                manager = await _db.Employees
                    .FirstOrDefaultAsync(e => e.EmployeeCode == dto.ManagerEmployeeCode.ToUpper() || e.FullName.ToLower() == dto.ManagerEmployeeCode.ToLower());

                if (manager != null)
                {
                    _db.ReportingRelationships.Add(new ReportingRelationship
                    {
                        EmployeeId = newEmployee.Id,
                        ManagerEmployeeId = manager.Id,
                        RelationshipType = "Primary",
                        IsPrimary = true,
                        IsActive = true
                    });
                }
            }

            // Provision initial Leave Balances (CL, SL, EL, CO)
            _db.LeaveBalances.AddRange(
                new LeaveBalanceRecord { EmployeeId = newEmployee.Id, LeaveType = "Casual Leave", ShortCode = "CL", TotalAllocated = 12, UsedDays = 0, AvailableDays = 12, ColorClass = "bg-emerald" },
                new LeaveBalanceRecord { EmployeeId = newEmployee.Id, LeaveType = "Sick Leave", ShortCode = "SL", TotalAllocated = 8, UsedDays = 0, AvailableDays = 8, ColorClass = "bg-info" },
                new LeaveBalanceRecord { EmployeeId = newEmployee.Id, LeaveType = "Earned Leave", ShortCode = "EL", TotalAllocated = 15, UsedDays = 0, AvailableDays = 15, ColorClass = "bg-primary" },
                new LeaveBalanceRecord { EmployeeId = newEmployee.Id, LeaveType = "Comp-Off", ShortCode = "CO", TotalAllocated = 2, UsedDays = 0, AvailableDays = 2, ColorClass = "bg-warning" }
            );

            // Provision Offer & Appointment Letter in Employee Documents
            var docCount = await _db.EmployeeDocuments.CountAsync();
            _db.EmployeeDocuments.Add(new EmployeeDocumentRecord
            {
                DocumentCode = $"DOC-OFFER-{(docCount + 1):D3}",
                EmployeeId = newEmployee.Id,
                Title = "Official Offer & Appointment Letter",
                Category = "Employment",
                CategoryLabel = "Employment Letter",
                IssueDate = DateTime.UtcNow.ToString("dd MMM yyyy"),
                FileSize = "1.2 MB",
                FileFormat = "PDF",
                Badge = "Verified",
                BadgeType = "emerald",
                Description = $"Issued by {creatorHr.FullName} (Main HR - {company.Name}) upon Employee Directory onboarding."
            });

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Employee '{newEmployee.FullName}' ({newEmployee.EmployeeCode}) created in '{company.Name}' Employee Directory by Main HR ({creatorHr.FullName}). They can now log in via POST /api/auth/login.",
                employee = new
                {
                    id = newEmployee.EmployeeCode,
                    newEmployee.EmployeeCode,
                    name = newEmployee.FullName,
                    email = newEmployee.Email,
                    initialPassword = dto.InitialPassword,
                    companyCode = company.CompanyCode,
                    companyName = company.Name,
                    portalType = newEmployee.PortalType,
                    level = level.Code,
                    role = !string.IsNullOrWhiteSpace(newEmployee.JobTitle) ? newEmployee.JobTitle : role.Name,
                    jobTitle = newEmployee.JobTitle,
                    systemRoleCode = role.Code,
                    department = dept.Name,
                    departmentCode = dept.Code,
                    type = newEmployee.EmploymentType,
                    location = newEmployee.WorkLocation,
                    status = newEmployee.WorkStatus,
                    manager = manager?.FullName ?? "Department Head",
                    createdByMainHr = creatorHr.FullName
                }
            });
        }

        /// <summary>
        /// Updates an existing employee in the Company's Employee Directory in PostgreSQL.
        /// </summary>
        [HttpPut("companies/{companyCode}/directory/employees/{id}")]
        [HttpPut("employee-directory/employees/{id}")]
        public async Task<IActionResult> UpdateEmployeeInDirectory(
            string id,
            [FromBody] MainHrUpdateEmployeeDto dto,
            string? companyCode = null)
        {
            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies.FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);
            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            var employee = await _db.Employees
                .Include(e => e.Department)
                .Include(e => e.Designation)
                .Include(e => e.OrganizationalLevel)
                .FirstOrDefaultAsync(e => e.CompanyId == company.Id && (e.Id.ToString() == id || e.EmployeeCode.ToLower() == id.ToLower()));

            if (employee == null)
                return NotFound(new { message = $"Employee '{id}' not found in company '{targetCompanyCode}'." });

            if (!string.IsNullOrWhiteSpace(dto.FullName)) employee.FullName = dto.FullName.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Email)) employee.Email = dto.Email.Trim().ToLowerInvariant();
            if (dto.Phone != null) employee.Phone = dto.Phone.Trim();
            if (!string.IsNullOrWhiteSpace(dto.EmploymentType)) employee.EmploymentType = dto.EmploymentType.Trim();
            if (!string.IsNullOrWhiteSpace(dto.WorkStatus)) employee.WorkStatus = dto.WorkStatus.Trim();
            if (!string.IsNullOrWhiteSpace(dto.WorkLocation)) employee.WorkLocation = dto.WorkLocation.Trim();

            if (!string.IsNullOrWhiteSpace(dto.DepartmentCode))
            {
                var targetDept = dto.DepartmentCode.Trim();
                if (targetDept.Equals("ENG", StringComparison.OrdinalIgnoreCase)) targetDept = "IT";
                var dept = await _db.Departments.FirstOrDefaultAsync(d => d.Code.ToLower() == targetDept.ToLower() || d.Name.ToLower() == targetDept.ToLower());
                if (dept != null) employee.DepartmentId = dept.Id;
            }

            if (!string.IsNullOrWhiteSpace(dto.LevelCode))
            {
                var lvl = await _db.OrganizationalLevels.FirstOrDefaultAsync(l => l.Code.ToLower() == dto.LevelCode.Trim().ToLower());
                if (lvl != null) employee.OrganizationalLevelId = lvl.Id;
            }

            if (!string.IsNullOrWhiteSpace(dto.JobTitle))
            {
                employee.JobTitle = dto.JobTitle.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(dto.DesignationCode))
            {
                employee.JobTitle = dto.DesignationCode.Trim();
            }

            if (!string.IsNullOrWhiteSpace(dto.RoleCode))
            {
                var role = await _db.Roles.FirstOrDefaultAsync(r => r.Code.ToLower() == dto.RoleCode.Trim().ToLower());
                if (role != null)
                {
                    var existingRole = await _db.EmployeeRoles.FirstOrDefaultAsync(er => er.EmployeeId == employee.Id && er.IsPrimary);
                    if (existingRole != null)
                    {
                        existingRole.RoleId = role.Id;
                    }
                    else
                    {
                        _db.EmployeeRoles.Add(new EmployeeRole { EmployeeId = employee.Id, RoleId = role.Id, IsPrimary = true });
                    }
                }
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Employee '{employee.EmployeeCode}' updated successfully.",
                employee = new
                {
                    id = employee.EmployeeCode,
                    employee.EmployeeCode,
                    name = employee.FullName,
                    email = employee.Email,
                    department = employee.Department?.Name,
                    role = !string.IsNullOrWhiteSpace(employee.JobTitle) ? employee.JobTitle : (employee.Designation?.Title ?? "Employee"),
                    jobTitle = employee.JobTitle,
                    status = employee.WorkStatus,
                    location = employee.WorkLocation
                }
            });
        }

        /// <summary>
        /// Deactivates or removes an employee from the Company Directory.
        /// </summary>
        [HttpDelete("companies/{companyCode}/directory/employees/{id}")]
        [HttpDelete("employee-directory/employees/{id}")]
        public async Task<IActionResult> DeleteEmployeeFromDirectory(string id, string? companyCode = null)
        {
            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies.FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);
            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            var employee = await _db.Employees
                .FirstOrDefaultAsync(e => e.CompanyId == company.Id && (e.Id.ToString() == id || e.EmployeeCode.ToLower() == id.ToLower()));

            if (employee == null)
                return NotFound(new { message = $"Employee '{id}' not found in company '{targetCompanyCode}'." });

            if (employee.IsMainHr)
                return BadRequest(new { message = "Main HR Administrator account cannot be deactivated or deleted." });

            employee.IsActive = false;
            employee.WorkStatus = "Inactive";
            await _db.SaveChangesAsync();

            return Ok(new { message = $"Employee '{employee.EmployeeCode}' deactivated successfully." });
        }

        // =========================================================================
        // 3. BULK IMPORT & CSV UPLOAD (/hr/employee-directory)
        // =========================================================================

        /// <summary>
        /// Main HR Action: Bulk imports multiple employee records into the Company's Employee Directory (/hr/employee-directory).
        /// </summary>
        [HttpPost(ApiConstants.Companies.CompanyBulkImport)]
        [HttpPost(ApiConstants.Companies.DirectoryBulkImport)]
        public async Task<IActionResult> BulkImportEmployees(
            [FromBody] BulkImportEmployeesDto dto,
            string? companyCode = null)
        {
            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies
                .FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);

            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            var hrIdentifier = (dto.CreatedByHrEmailOrCode ?? company.MainHrEmail).Trim().ToLowerInvariant();
            var creatorHr = await _db.Employees
                .FirstOrDefaultAsync(e =>
                    e.CompanyId == company.Id &&
                    (e.Email.ToLower() == hrIdentifier || e.EmployeeCode.ToLower() == hrIdentifier))
                ?? await _db.Employees.FirstOrDefaultAsync(e => e.CompanyId == company.Id && e.IsMainHr);

            if (creatorHr == null)
            {
                return StatusCode(403, new
                {
                    message = $"Access Denied: Main HR Administrator of '{company.Name}' ({company.CompanyCode}) must be active to import employees."
                });
            }

            var result = await ProcessBulkImportAsync(dto.Employees, company, creatorHr);
            return Ok(result);
        }

        /// <summary>
        /// Main HR Action: Uploads and imports a CSV file containing employee records into the Employee Directory.
        /// Exact CSV Headers: FullName,Email,DepartmentCode,DesignationCode,RoleCode,EmploymentType,WorkLocation,Phone,InitialPassword,ManagerEmployeeCode
        /// </summary>
        [HttpPost(ApiConstants.Companies.CompanyImportCsv)]
        [HttpPost(ApiConstants.Companies.DirectoryImportCsv)]
        public async Task<IActionResult> ImportEmployeesFromCsv(
            IFormFile file,
            [FromForm] string? createdByHrEmailOrCode = null,
            string? companyCode = null)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { message = "Please upload a valid CSV file." });
            }

            var claimCompanyCode = User.FindFirst("company_code")?.Value;
            var targetCompanyCode = (!string.IsNullOrWhiteSpace(companyCode) ? companyCode : (claimCompanyCode ?? "CMP-001")).ToUpper();

            var company = await _db.Companies
                .FirstOrDefaultAsync(c => c.CompanyCode == targetCompanyCode);

            if (company == null)
                return NotFound(new { message = $"Company '{targetCompanyCode}' not found." });

            var hrIdentifier = (createdByHrEmailOrCode ?? company.MainHrEmail).Trim().ToLowerInvariant();
            var creatorHr = await _db.Employees
                .FirstOrDefaultAsync(e =>
                    e.CompanyId == company.Id &&
                    (e.Email.ToLower() == hrIdentifier || e.EmployeeCode.ToLower() == hrIdentifier))
                ?? await _db.Employees.FirstOrDefaultAsync(e => e.CompanyId == company.Id && e.IsMainHr);

            if (creatorHr == null)
            {
                return StatusCode(403, new { message = "Main HR Administrator not found for this company." });
            }

            var parsedEmployees = new List<MainHrCreateEmployeeDto>();
            using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8))
            {
                var headerLine = await reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(headerLine))
                {
                    return BadRequest(new { message = "The CSV file is empty." });
                }

                var headers = ParseCsvLine(headerLine)
                    .Select(h => h.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", ""))
                    .ToList();

                int idxEmpCode = headers.FindIndex(h => h is "employeecode" or "empcode" or "code" or "id" or "employeeid");
                int idxFullName = headers.FindIndex(h => h is "fullname" or "name");
                int idxEmail = headers.FindIndex(h => h is "email" or "workemail");
                int idxDept = headers.FindIndex(h => h is "departmentcode" or "department" or "dept");
                int idxLevel = headers.FindIndex(h => h is "levelcode" or "level" or "orglevel");
                int idxJobTitle = headers.FindIndex(h => h is "jobtitle" or "title" or "position");
                int idxDesig = headers.FindIndex(h => h is "designationcode" or "designation" or "role");
                int idxRole = headers.FindIndex(h => h is "rolecode" or "systemrole" or "systemrolecode");
                int idxType = headers.FindIndex(h => h is "employmenttype" or "type");
                int idxLoc = headers.FindIndex(h => h is "worklocation" or "location");
                int idxPhone = headers.FindIndex(h => h is "phone" or "phonenumber");
                int idxPassword = headers.FindIndex(h => h is "initialpassword" or "password");
                int idxManager = headers.FindIndex(h => h is "manageremployeecode" or "manager" or "managercode");

                if (idxFullName == -1 || idxEmail == -1)
                {
                    return BadRequest(new
                    {
                        message = "Invalid CSV format. Header line must contain at least 'FullName' and 'Email' columns. Example: EmployeeCode,FullName,Email,DepartmentCode,LevelCode,JobTitle,RoleCode,EmploymentType,WorkLocation,Phone,InitialPassword,ManagerEmployeeCode"
                    });
                }

                string? line;
                while ((line = await reader.ReadLineAsync()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var cols = ParseCsvLine(line);
                    if (cols.Count <= Math.Max(idxFullName, idxEmail)) continue;

                    var name = cols[idxFullName].Trim();
                    var email = cols[idxEmail].Trim();
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email)) continue;

                    var jobTitleVal = idxJobTitle >= 0 && idxJobTitle < cols.Count && !string.IsNullOrWhiteSpace(cols[idxJobTitle])
                        ? cols[idxJobTitle].Trim()
                        : (idxDesig >= 0 && idxDesig < cols.Count && !string.IsNullOrWhiteSpace(cols[idxDesig]) ? cols[idxDesig].Trim() : "Software Engineer");

                    parsedEmployees.Add(new MainHrCreateEmployeeDto
                    {
                        CreatedByHrEmailOrCode = creatorHr.Email,
                        EmployeeCode = idxEmpCode >= 0 && idxEmpCode < cols.Count && !string.IsNullOrWhiteSpace(cols[idxEmpCode]) ? cols[idxEmpCode].Trim() : null,
                        FullName = name,
                        Email = email,
                        DepartmentCode = idxDept >= 0 && idxDept < cols.Count && !string.IsNullOrWhiteSpace(cols[idxDept]) ? cols[idxDept].Trim() : "IT",
                        LevelCode = idxLevel >= 0 && idxLevel < cols.Count && !string.IsNullOrWhiteSpace(cols[idxLevel]) ? cols[idxLevel].Trim() : null,
                        JobTitle = jobTitleVal,
                        DesignationCode = jobTitleVal,
                        RoleCode = idxRole >= 0 && idxRole < cols.Count && !string.IsNullOrWhiteSpace(cols[idxRole]) ? cols[idxRole].Trim() : null,
                        EmploymentType = idxType >= 0 && idxType < cols.Count && !string.IsNullOrWhiteSpace(cols[idxType]) ? cols[idxType].Trim() : "Full-time",
                        WorkLocation = idxLoc >= 0 && idxLoc < cols.Count && !string.IsNullOrWhiteSpace(cols[idxLoc]) ? cols[idxLoc].Trim() : "Hyderabad HQ, India",
                        Phone = idxPhone >= 0 && idxPhone < cols.Count && !string.IsNullOrWhiteSpace(cols[idxPhone]) ? cols[idxPhone].Trim() : "+91 98450 55667",
                        InitialPassword = idxPassword >= 0 && idxPassword < cols.Count && !string.IsNullOrWhiteSpace(cols[idxPassword]) ? cols[idxPassword].Trim() : "Welcome@123",
                        ManagerEmployeeCode = idxManager >= 0 && idxManager < cols.Count && !string.IsNullOrWhiteSpace(cols[idxManager]) ? cols[idxManager].Trim() : null
                    });
                }
            }

            var result = await ProcessBulkImportAsync(parsedEmployees, company, creatorHr);
            return Ok(result);
        }

        private async Task<BulkImportResultDto> ProcessBulkImportAsync(
            List<MainHrCreateEmployeeDto> items,
            Company company,
            Employee creatorHr)
        {
            var result = new BulkImportResultDto
            {
                TotalSubmitted = items.Count
            };

            if (items.Count == 0)
            {
                result.Messages.Add("No employee records provided.");
                return result;
            }

            // In-memory cache for ultra-fast lookup
            var allDepts = await _db.Departments.ToListAsync();
            var allDesigs = await _db.Designations.Include(d => d.OrganizationalLevel).ToListAsync();
            var allLevels = await _db.OrganizationalLevels.ToListAsync();
            var allRoles = await _db.Roles.ToListAsync();
            var existingEmails = (await _db.Employees.Select(e => e.Email.ToLower()).ToListAsync()).ToHashSet();

            var defaultDept = allDepts.FirstOrDefault(d => d.Code == "IT") ?? allDepts.First();
            var defaultDesig = allDesigs.FirstOrDefault(d => d.Code == "DESIG_DEV") ?? allDesigs.FirstOrDefault();
            var defaultLevel = allLevels.FirstOrDefault(l => l.Code == "L8") ?? allLevels.FirstOrDefault();
            var defaultRole = allRoles.FirstOrDefault(r => r.Code == SystemRoleCodes.EmpEmployee || r.Code == SystemRoleCodes.Developer) ?? allRoles.First();

            var prefix = company.CompanyCode.StartsWith("SUBK", StringComparison.OrdinalIgnoreCase) ? "SUBK" : (company.CompanyCode == "CMP-002" ? "NX" : "EMP");
            var companyEmpCount = await _db.Employees.CountAsync(e => e.CompanyId == company.Id);
            var initialDocCount = await _db.EmployeeDocuments.CountAsync();

            var existingCodes = (await _db.Employees
                .Where(e => e.CompanyId == company.Id)
                .Select(e => e.EmployeeCode.ToLower())
                .ToListAsync())
                .ToHashSet();

            var deptCounters = await _db.Employees
                .Where(e => e.CompanyId == company.Id && e.DepartmentId != null)
                .GroupBy(e => e.DepartmentId)
                .Select(g => new { DeptId = g.Key!.Value, Count = g.Count() })
                .ToDictionaryAsync(x => x.DeptId, x => x.Count);

            var batchEmployees = new List<Employee>();
            var batchRoles = new List<EmployeeRole>();
            var batchLeaves = new List<LeaveBalanceRecord>();
            var batchDocs = new List<EmployeeDocumentRecord>();
            var empManagerMap = new Dictionary<Guid, string>();

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.FullName) || string.IsNullOrWhiteSpace(item.Email))
                {
                    result.TotalSkipped++;
                    result.Messages.Add("Skipped record: Missing Name or Email.");
                    continue;
                }

                var normalizedEmail = item.Email.Trim().ToLowerInvariant();
                if (existingEmails.Contains(normalizedEmail))
                {
                    result.TotalSkipped++;
                    result.Messages.Add($"Skipped '{normalizedEmail}': Email already exists.");
                    continue;
                }

                // Resolve Dept (with alias mapping for legacy codes)
                var rawDept = (item.DepartmentCode ?? "IT").Trim().ToUpper();
                var mappedDeptCode = rawDept switch
                {
                    "ENG" or "ENG-FE" or "ENG-BE" or "ENG-MOB" or "ENG-FS" or "ENG-ARCH" or "DEVOPS" or "QA" or "DATA" or "AI" or "SEC" => "IT",
                    "PROD" or "AGILE" or "UX" => "PMO",
                    "FIN" or "FINANCE" or "ACC" or "ACCOUNTING" => "FIN",
                    "PEOPLE" or "TALENT" => "HR",
                    "SUPPORT" or "HELPDESK" => "CS",
                    "MARKETING" or "GROWTH" => "MKT",
                    "LEGAL" or "COMPLIANCE" or "AUDIT" => "LEGAL",
                    "PROCUREMENT" or "VENDOR" or "SOURCING" => "PROC",
                    "OPS" or "OPERATIONS" or "ADMIN" => "OPS",
                    "EXEC" or "EXECUTIVE" or "LEADERSHIP" => "EXEC",
                    _ => rawDept
                };

                var dept = allDepts.FirstOrDefault(d => d.Code.Equals(mappedDeptCode, StringComparison.OrdinalIgnoreCase) || d.Name.Equals(mappedDeptCode, StringComparison.OrdinalIgnoreCase))
                    ?? defaultDept;

                // Resolve Designation & Level
                var desigCode = (item.DesignationCode ?? "").Trim();
                var desig = allDesigs.FirstOrDefault(d => d.Code.Equals(desigCode, StringComparison.OrdinalIgnoreCase) || d.Title.Equals(desigCode, StringComparison.OrdinalIgnoreCase))
                    ?? defaultDesig;

                // Resolve Role
                var targetRoleCode = !string.IsNullOrWhiteSpace(item.RoleCode)
                    ? item.RoleCode.Trim().ToUpper()
                    : (desig?.DefaultRoleCode ?? SystemRoleCodes.EmpEmployee);

                var role = allRoles.FirstOrDefault(r => r.Code.Equals(targetRoleCode, StringComparison.OrdinalIgnoreCase))
                    ?? defaultRole;

                var portalType = (role.Code == SystemRoleCodes.EmpHrAdmin ||
                                  role.Code == SystemRoleCodes.EmpHrExecutive ||
                                  role.Code == SystemRoleCodes.EmpPayrollAdmin ||
                                  (dept.Code == "HR" && role.Code == SystemRoleCodes.EmpDeptManager))
                    ? PortalTypes.Hr
                    : PortalTypes.Employee;

                // Resolve Employee Code (Department-specific)
                string employeeCode;
                if (!string.IsNullOrWhiteSpace(item.EmployeeCode))
                {
                    employeeCode = item.EmployeeCode.Trim().ToUpper();
                    if (existingCodes.Contains(employeeCode.ToLower()))
                    {
                        result.TotalSkipped++;
                        result.Messages.Add($"Skipped '{item.FullName}': Employee code '{employeeCode}' already exists.");
                        continue;
                    }
                }
                else
                {
                    if (!deptCounters.TryGetValue(dept.Id, out var currentDeptCount))
                    {
                        currentDeptCount = 0;
                    }
                    currentDeptCount++;
                    deptCounters[dept.Id] = currentDeptCount;
                    employeeCode = $"{prefix}-{dept.Code}-{currentDeptCount:D3}";
                    while (existingCodes.Contains(employeeCode.ToLower()))
                    {
                        currentDeptCount++;
                        deptCounters[dept.Id] = currentDeptCount;
                        employeeCode = $"{prefix}-{dept.Code}-{currentDeptCount:D3}";
                    }
                }
                existingCodes.Add(employeeCode.ToLower());

                var resolvedLevel = !string.IsNullOrWhiteSpace(item.LevelCode)
                    ? allLevels.FirstOrDefault(l => l.Code.Equals(item.LevelCode.Trim(), StringComparison.OrdinalIgnoreCase))
                    : null;
                var resolvedLevelId = resolvedLevel?.Id ?? desig?.OrganizationalLevelId ?? defaultLevel?.Id;

                var resolvedJobTitle = !string.IsNullOrWhiteSpace(item.JobTitle)
                    ? item.JobTitle.Trim()
                    : (!string.IsNullOrWhiteSpace(item.DesignationCode) ? item.DesignationCode.Trim() : (desig?.Title ?? "Software Engineer"));

                var newEmp = new Employee
                {
                    Id = Guid.NewGuid(),
                    EmployeeCode = employeeCode,
                    FullName = item.FullName.Trim(),
                    Email = normalizedEmail,
                    PortalType = portalType,
                    CompanyId = company.Id,
                    IsMainHr = false,
                    DepartmentId = dept.Id,
                    DesignationId = desig?.Id,
                    OrganizationalLevelId = resolvedLevelId,
                    JobTitle = resolvedJobTitle,
                    Phone = !string.IsNullOrWhiteSpace(item.Phone) ? item.Phone.Trim() : "+91 98450 55667",
                    EmploymentType = !string.IsNullOrWhiteSpace(item.EmploymentType) ? item.EmploymentType.Trim() : "Full-time",
                    WorkLocation = !string.IsNullOrWhiteSpace(item.WorkLocation) ? item.WorkLocation.Trim() : "Hyderabad HQ, India",
                    WorkStatus = "Active",
                    CreatedByEmployeeId = creatorHr.Id,
                    JoinedAt = DateTime.UtcNow
                };
                newEmp.PasswordHash = _passwordHasher.HashPassword(newEmp, !string.IsNullOrWhiteSpace(item.InitialPassword) ? item.InitialPassword : "Welcome@12345");

                batchEmployees.Add(newEmp);
                existingEmails.Add(normalizedEmail);
                if (!string.IsNullOrWhiteSpace(item.ManagerEmployeeCode))
                {
                    empManagerMap[newEmp.Id] = item.ManagerEmployeeCode.Trim();
                }

                batchRoles.Add(new EmployeeRole
                {
                    EmployeeId = newEmp.Id,
                    RoleId = role.Id,
                    IsPrimary = true
                });

                // Leave Balances
                batchLeaves.AddRange(new[]
                {
                    new LeaveBalanceRecord { EmployeeId = newEmp.Id, LeaveType = "Casual Leave", ShortCode = "CL", TotalAllocated = 12, UsedDays = 0, AvailableDays = 12, ColorClass = "bg-emerald" },
                    new LeaveBalanceRecord { EmployeeId = newEmp.Id, LeaveType = "Sick Leave", ShortCode = "SL", TotalAllocated = 8, UsedDays = 0, AvailableDays = 8, ColorClass = "bg-info" },
                    new LeaveBalanceRecord { EmployeeId = newEmp.Id, LeaveType = "Earned Leave", ShortCode = "EL", TotalAllocated = 15, UsedDays = 0, AvailableDays = 15, ColorClass = "bg-primary" },
                    new LeaveBalanceRecord { EmployeeId = newEmp.Id, LeaveType = "Comp-Off", ShortCode = "CO", TotalAllocated = 2, UsedDays = 0, AvailableDays = 2, ColorClass = "bg-warning" }
                });

                // Offer Letter Document
                initialDocCount++;
                batchDocs.Add(new EmployeeDocumentRecord
                {
                    DocumentCode = $"DOC-OFFER-{initialDocCount:D3}",
                    EmployeeId = newEmp.Id,
                    Title = "Official Offer & Appointment Letter",
                    Category = "Employment",
                    CategoryLabel = "Employment Letter",
                    IssueDate = DateTime.UtcNow.ToString("dd MMM yyyy"),
                    FileSize = "1.2 MB",
                    FileFormat = "PDF",
                    Badge = "Verified",
                    BadgeType = "emerald",
                    Description = $"Issued by {creatorHr.FullName} upon Employee Directory bulk import."
                });

                var resolvedRoleTitle = !string.IsNullOrWhiteSpace(newEmp.JobTitle)
                    ? newEmp.JobTitle
                    : (desig?.Title ?? role.Name);

                var resolvedLevelCode = desig?.OrganizationalLevel?.Code
                    ?? allLevels.FirstOrDefault(l => l.Id == resolvedLevelId)?.Code
                    ?? "L8";

                result.TotalImported++;
                result.ImportedEmployees.Add(new
                {
                    employeeCode = newEmp.EmployeeCode,
                    name = newEmp.FullName,
                    email = newEmp.Email,
                    department = dept.Name,
                    role = resolvedRoleTitle,
                    level = resolvedLevelCode,
                    portalType = newEmp.PortalType
                });
            }

            if (batchEmployees.Count > 0)
            {
                await _db.Employees.AddRangeAsync(batchEmployees);
                await _db.EmployeeRoles.AddRangeAsync(batchRoles);
                await _db.LeaveBalances.AddRangeAsync(batchLeaves);
                await _db.EmployeeDocuments.AddRangeAsync(batchDocs);
                await _db.SaveChangesAsync();

                if (empManagerMap.Count > 0)
                {
                    var allCompanyEmployees = await _db.Employees
                        .Where(e => e.CompanyId == company.Id)
                        .ToListAsync();
                    var empByCode = allCompanyEmployees
                        .Where(e => !string.IsNullOrEmpty(e.EmployeeCode))
                        .ToDictionary(e => e.EmployeeCode.ToLowerInvariant(), e => e);

                    var batchReporting = new List<ReportingRelationship>();
                    foreach (var (empId, mgrCode) in empManagerMap)
                    {
                        if (empByCode.TryGetValue(mgrCode.ToLowerInvariant(), out var mgr) && mgr.Id != empId)
                        {
                            batchReporting.Add(new ReportingRelationship
                            {
                                EmployeeId = empId,
                                ManagerEmployeeId = mgr.Id,
                                RelationshipType = "Primary",
                                IsPrimary = true,
                                IsActive = true
                            });
                        }
                    }

                    if (batchReporting.Count > 0)
                    {
                        await _db.ReportingRelationships.AddRangeAsync(batchReporting);
                        await _db.SaveChangesAsync();
                    }
                }
            }

            result.Messages.Add($"Successfully imported {result.TotalImported} employees into {company.Name} ({company.CompanyCode}).");
            return result;
        }

        private static List<string> ParseCsvLine(string line)
        {
            var values = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '\"')
                    {
                        sb.Append('\"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    values.Add(sb.ToString().Trim());
                    sb.Clear();
                }
                else
                {
                    sb.Append(c);
                }
            }
            values.Add(sb.ToString().Trim());
            return values;
        }
    }
}
