using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkSphere.API.Constants;
using WorkSphere.API.Models;

namespace WorkSphere.API.Data
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(AppDbContext db)
        {
            await db.Database.EnsureCreatedAsync();

            // Clean up any previously seeded dummy operational data or legacy schema/seeds
            await CleanupSeededDummyDataAsync(db);

            // Ensure old unique index on department name doesn't block re-seed
            try
            {
                await db.Database.ExecuteSqlRawAsync(@"DROP INDEX IF EXISTS ""IX_departments_name"";");
                // Clear any legacy seeded role permissions so HR configures them freshly from a blank state
                await db.Database.ExecuteSqlRawAsync(@"TRUNCATE TABLE ""role_permissions"";");
            }
            catch
            {
                // Ignore if index or table does not exist
            }

            // 1. Exactly 11 Top-Level Departments (No Subdepartments)
            var deptByCode = await SeedDepartmentsAsync(db);

            // 2. Levels (L1-L10), Roles (23), and Permissions (13 Modules x 8 Actions)
            if (!await db.OrganizationalLevels.AnyAsync())
            {
                await SeedLevelsRolesAndPermissionsAsync(db);
            }

            // 3. Exactly ONE Company (WorkSphere Technologies Pvt. Ltd.) and its Main HR Administrator (Victoria Sterling)
            await SeedCompaniesAsync(db, deptByCode);

            // 4. Standard Approval Workflows for Leave, Resignation, Promotion, etc.
            await SeedApprovalWorkflowsAsync(db);
        }

        /// <summary>
        /// Cleans up legacy dummy data so the database adheres cleanly to the revised blueprint:
        /// Exactly one company (Sub-K IMPACT Solutions Ltd.), departments, levels, and roles.
        /// </summary>
        private static async Task CleanupSeededDummyDataAsync(AppDbContext db)
        {
            var company = await db.Companies.FirstOrDefaultAsync();
            var companyCount = await db.Companies.CountAsync();
            var hasOtherEmployees = await db.Employees.AnyAsync(e => e.Email.ToLower() != "hr@subk.co.in");
            var hasOperationalData = await db.TaskItems.AnyAsync()
                || await db.Projects.AnyAsync()
                || await db.LeaveProposals.AnyAsync()
                || await db.EmployeeRequests.AnyAsync()
                || await db.EmployeeDocuments.AnyAsync()
                || await db.Teams.AnyAsync()
                || await db.MonthlyPayrollSlips.AnyAsync()
                || await db.AttendanceLogs.AnyAsync();

            if (companyCount == 1 && company != null && company.Name == "Sub-K IMPACT Solutions Ltd." && !hasOtherEmployees && !hasOperationalData)
            {
                return;
            }

            // Cleanly recreate database schema to completely wipe all dummy operational records
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
        }

        /// <summary>
        /// Seeds exactly the 11 consolidated top-level departments from the blueprint.
        /// Subdepartments are eliminated (all technical and product teams belong under IT).
        /// </summary>
        private static async Task<Dictionary<string, Department>> SeedDepartmentsAsync(AppDbContext db)
        {
            var existing = await db.Departments.ToDictionaryAsync(d => d.Code, StringComparer.OrdinalIgnoreCase);

            var topLevelSpecs = new (string Code, string Name, string Description)[]
            {
                ("IT",    "IT & Technology",                   "Core software engineering, platform infrastructure, cloud architecture, cybersecurity, and QA"),
                ("HR",    "Human Resources",                    "Talent acquisition, employee relations, payroll support, benefits, and HR strategy"),
                ("FIN",   "Finance & Accounting",               "Financial planning, accounting, bookkeeping, budgets, treasury, and tax management"),
                ("OPS",   "Operations & Administration",        "Facility management, workspace administration, logistics, and company daily operations"),
                ("PMO",   "Project Management Office",          "Project governance, scrum orchestration, agile delivery tracking, and resource alignment"),
                ("SALES", "Sales & Business Development",       "Direct enterprise sales, solution consulting, partnerships, and revenue acquisition"),
                ("MKT",   "Marketing & Communications",         "Product marketing, digital campaigns, brand communication, content, and events"),
                ("CS",    "Customer Support & Success",         "Customer onboarding, account management, tier 1-3 helpdesk, and client retention"),
                ("LEGAL", "Legal & Compliance",                 "Regulatory compliance, labor law, contractual reviews, and intellectual property"),
                ("PROC",  "Procurement & Vendor Management",    "Vendor onboarding, purchasing, supplier SLA evaluation, and contract renewals"),
                ("EXEC",  "Executive Leadership",               "Board of directors, CEO, C-suite executives, and strategic leadership")
            };

            var result = new Dictionary<string, Department>(StringComparer.OrdinalIgnoreCase);

            foreach (var spec in topLevelSpecs)
            {
                if (existing.TryGetValue(spec.Code, out var found))
                {
                    found.Name = spec.Name;
                    found.Description = spec.Description;
                    found.ParentDepartmentId = null;
                    result[spec.Code] = found;
                }
                else
                {
                    var created = new Department
                    {
                        Code = spec.Code,
                        Name = spec.Name,
                        Description = spec.Description,
                        IsActive = true
                    };
                    db.Departments.Add(created);
                    result[spec.Code] = created;
                }
            }

            // Clean up any old departments not in the revised 11
            var validCodes = topLevelSpecs.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var toRemove = existing.Values.Where(d => !validCodes.Contains(d.Code)).ToList();
            if (toRemove.Count > 0)
            {
                db.Departments.RemoveRange(toRemove);
            }

            await db.SaveChangesAsync();
            return result;
        }

        /// <summary>
        /// Seeds shared L1-L10 Organizational Levels, 23 System Roles, and 13 Modules x 8 Actions Permissions.
        /// Designations master table is intentionally bypassed/empty.
        /// </summary>
        private static async Task SeedLevelsRolesAndPermissionsAsync(AppDbContext db)
        {
            // ---------------------------------------------------------
            // 1. Organizational Levels: Exactly L1 to L10 (Shared Hierarchy)
            // ---------------------------------------------------------
            var levels = new List<OrganizationalLevel>
            {
                new() { Code = "L1",  Name = "Executive Board / C-Level",               HierarchyTrack = HierarchyTracks.Organization, RankOrder = 1,  Description = "CEO, MD, Executive Board" },
                new() { Code = "L2",  Name = "Executive Vice President / Chief Officer", HierarchyTrack = HierarchyTracks.Organization, RankOrder = 2,  Description = "CTO, CHRO, CFO, COO, CMO, VP" },
                new() { Code = "L3",  Name = "Director / Head of Department",          HierarchyTrack = HierarchyTracks.Organization, RankOrder = 3,  Description = "Engineering Director, Head of HR, Head of Sales" },
                new() { Code = "L4",  Name = "Senior Management",                       HierarchyTrack = HierarchyTracks.Organization, RankOrder = 4,  Description = "Senior Manager, PMO Lead, Principal Architect" },
                new() { Code = "L5",  Name = "Middle Management / Functional Lead",    HierarchyTrack = HierarchyTracks.Organization, RankOrder = 5,  Description = "Engineering Manager, HR Manager, Finance Manager" },
                new() { Code = "L6",  Name = "Team Leadership / Senior Professional",  HierarchyTrack = HierarchyTracks.Organization, RankOrder = 6,  Description = "Team Lead, Technical Lead, Senior Recruiter, Senior PM" },
                new() { Code = "L7",  Name = "Senior Operational / Technical Specialist", HierarchyTrack = HierarchyTracks.Organization, RankOrder = 7, Description = "Senior Developer, Senior Analyst, Senior HR Executive" },
                new() { Code = "L8",  Name = "Mid-Level Professional",                  HierarchyTrack = HierarchyTracks.Organization, RankOrder = 8,  Description = "Software Engineer, HR Executive, Operations Associate" },
                new() { Code = "L9",  Name = "Associate / Junior Professional",         HierarchyTrack = HierarchyTracks.Organization, RankOrder = 9,  Description = "Junior Developer, Junior Recruiter, Support Associate" },
                new() { Code = "L10", Name = "Entry Level / Trainee / Intern",          HierarchyTrack = HierarchyTracks.Organization, RankOrder = 10, Description = "Graduate Engineer Trainee, HR Intern, Apprentice" }
            };

            db.OrganizationalLevels.AddRange(levels);
            await db.SaveChangesAsync();

            // ---------------------------------------------------------
            // 2. Exactly 23 System Roles
            // ---------------------------------------------------------
            var roles = new List<Role>
            {
                new() { Code = SystemRoleCodes.EmpHrAdmin,            Name = "HR Administrator",              HierarchyTrack = HierarchyTracks.Organization, Description = "Full administrative ownership of HR domain, employee directory, and people ops" },
                new() { Code = SystemRoleCodes.EmpSuperAdmin,          Name = "Super Administrator",           HierarchyTrack = HierarchyTracks.Organization, Description = "Full tenant platform control across all system modules and operations" },
                new() { Code = SystemRoleCodes.EmpOrgAdmin,            Name = "Organization Administrator",    HierarchyTrack = HierarchyTracks.Organization, Description = "Company-wide administrative oversight, governance, and organizational settings" },
                new() { Code = SystemRoleCodes.EmpDeptManager,         Name = "Department Manager",            HierarchyTrack = HierarchyTracks.Organization, Description = "Head of an organizational department overseeing projects, staff, and budgets" },
                new() { Code = SystemRoleCodes.EmpProjectManager,      Name = "Project Manager",               HierarchyTrack = HierarchyTracks.Organization, Description = "Manages end-to-end delivery of customer and internal engineering initiatives" },
                new() { Code = SystemRoleCodes.EmpTeamLead,            Name = "Team Lead",                     HierarchyTrack = HierarchyTracks.Organization, Description = "Technical and sprint lead supervising frontline engineers and tasks" },
                new() { Code = SystemRoleCodes.EmpEmployee,            Name = "Standard Employee",             HierarchyTrack = HierarchyTracks.Organization, Description = "Standard contributor self-service access to portal, workspace, and tasks" },
                new() { Code = SystemRoleCodes.EmpRecruiter,           Name = "Recruiter",                     HierarchyTrack = HierarchyTracks.Organization, Description = "Sourcing, screening, scheduling candidates, and pipeline progression" },
                new() { Code = SystemRoleCodes.EmpHrExecutive,         Name = "HR Executive",                  HierarchyTrack = HierarchyTracks.Organization, Description = "Daily people operations, onboarding workflows, leave tracking, and records" },
                new() { Code = SystemRoleCodes.EmpPayrollAdmin,        Name = "Payroll Administrator",         HierarchyTrack = HierarchyTracks.Organization, Description = "Payroll computation, salary slips, deductions, and compensation payouts" },
                new() { Code = SystemRoleCodes.EmpFinanceManager,      Name = "Finance Manager",               HierarchyTrack = HierarchyTracks.Organization, Description = "Budget allocations, expenditure sign-offs, and financial reconciliations" },
                new() { Code = SystemRoleCodes.EmpAttendanceAdmin,     Name = "Attendance Administrator",      HierarchyTrack = HierarchyTracks.Organization, Description = "Biometric/clock-in tracking, shift scheduling, and attendance approvals" },
                new() { Code = SystemRoleCodes.EmpLeaveAdmin,          Name = "Leave Administrator",           HierarchyTrack = HierarchyTracks.Organization, Description = "Leave policy compliance, quota adjustments, and company-wide leave reviews" },
                new() { Code = SystemRoleCodes.EmpRecruitmentManager,  Name = "Recruitment Manager",           HierarchyTrack = HierarchyTracks.Organization, Description = "Talent acquisition leadership, requisition approvals, and hiring targets" },
                new() { Code = SystemRoleCodes.EmpReportsAnalyst,      Name = "Reports Analyst",               HierarchyTrack = HierarchyTracks.Organization, Description = "Data extraction, metric dashboards, audit reports, and executive analytics" },
                new() { Code = SystemRoleCodes.EmpSupportAgent,        Name = "Support Agent",                 HierarchyTrack = HierarchyTracks.Organization, Description = "Internal IT, HR, and facilities helpdesk ticket resolution and fulfillment" },
                new() { Code = SystemRoleCodes.EmpItAdmin,             Name = "IT Administrator",              HierarchyTrack = HierarchyTracks.Organization, Description = "Workstation provisioning, access credentials, and security oversight" },
                new() { Code = SystemRoleCodes.EmpTaskManager,         Name = "Task Manager",                  HierarchyTrack = HierarchyTracks.Organization, Description = "Sprint boards, task allocation, milestone tracking, and task workflow approval" },
                new() { Code = SystemRoleCodes.EmpTeamCoordinator,     Name = "Team Coordinator",              HierarchyTrack = HierarchyTracks.Organization, Description = "Scrum ceremony scheduling, meeting logs, and cross-team communications" },
                new() { Code = SystemRoleCodes.EmpDocumentAdmin,       Name = "Document Administrator",        HierarchyTrack = HierarchyTracks.Organization, Description = "Company policy distribution, NDA management, and compliance documents" },
                new() { Code = SystemRoleCodes.EmpRequestApprover,     Name = "Request Approver",              HierarchyTrack = HierarchyTracks.Organization, Description = "Authorized approver for general employee self-service tickets and requests" },
                new() { Code = SystemRoleCodes.EmpAuditor,             Name = "Compliance Auditor",            HierarchyTrack = HierarchyTracks.Organization, Description = "Read-only audit inspector for compliance, ISO verification, and governance" },
                new() { Code = SystemRoleCodes.EmpDeptCoordinator,     Name = "Department Coordinator",        HierarchyTrack = HierarchyTracks.Organization, Description = "Administrative assistant assisting department managers with scheduling & records" }
            };

            db.Roles.AddRange(roles);
            await db.SaveChangesAsync();

            // ---------------------------------------------------------
            // 3. Permissions: 13 Fixed Modules x 8 Actions
            // ---------------------------------------------------------
            var permissionActions = PermissionActions.All;
            var permissions = new List<Permission>();

            foreach (var (modCode, modName, _) in PermissionModules.ModuleDefinitions)
            {
                foreach (var action in permissionActions)
                {
                    permissions.Add(new Permission
                    {
                        Module = modCode,
                        Action = action,
                        Code = $"{modCode}.{action}",
                        Description = $"{action} action in {modName}"
                    });
                }
            }

            db.Permissions.AddRange(permissions);
            await db.SaveChangesAsync();

            // ---------------------------------------------------------
            // 4. Role Permissions Matrix: Intentionally left blank by default
            // Main HR assigns permissions freshly via the UI permissions table.
            // ---------------------------------------------------------
            // db.RolePermissions left empty upon initial seed as requested by user.
        }

        /// <summary>
        /// Seeds exactly ONE Company (Sub-K IMPACT Solutions Ltd.)
        /// with its Main HR Administrator account placed at Level L2 with EMP_HR_ADMIN and EMP_ORG_ADMIN.
        /// Zero dummy operational records or additional companies are seeded.
        /// </summary>
        private static async Task SeedCompaniesAsync(
            AppDbContext db,
            Dictionary<string, Department> deptByCode)
        {
            if (await db.Companies.AnyAsync())
            {
                return;
            }

            var hasher = new PasswordHasher<Employee>();
            var levelByCode = await db.OrganizationalLevels.ToDictionaryAsync(l => l.Code);
            var roleByCode = await db.Roles.ToDictionaryAsync(r => r.Code);

            // Registered Company: Sub-K IMPACT Solutions Ltd. (Finance & Financial Inclusion)
            var company1 = new Company
            {
                CompanyCode = "SUBK-001",
                ExternalRegistrationId = "EXT-REG-SUBK-2010",
                Name = "Sub-K IMPACT Solutions Ltd.",
                Domain = "subk.co.in",
                Industry = "Digital Financial Services & Financial Inclusion",
                CompanySize = "500-1000 Employees",
                Headquarters = "Hyderabad, Telangana, India",
                ExternalWebsiteUrl = "https://subk.co.in",
                RegistrationSource = "EXTERNAL_MAIN_WEBSITE",
                SubscriptionPlan = "Enterprise Financial Edition",
                MainHrEmail = "Hr@subk.co.in",
                MainHrName = "Sub-K HR Operations",
                IsActive = true,
                RegisteredAt = DateTime.UtcNow.AddYears(-2)
            };

            db.Companies.Add(company1);
            await db.SaveChangesAsync();

            // Provision Main HR Account for Sub-K at Level L2 with EMP_HR_ADMIN & EMP_ORG_ADMIN
            var wsMainHr = new Employee
            {
                EmployeeCode = "HR-001",
                FullName = "Sub-K HR Operations",
                Email = "Hr@subk.co.in",
                PortalType = PortalTypes.Hr,
                CompanyId = company1.Id,
                IsMainHr = true,
                DepartmentId = deptByCode["HR"].Id,
                OrganizationalLevelId = levelByCode["L2"].Id,
                JobTitle = "Head of Human Resources & People Operations",
                Phone = "+91 40 4000 1234",
                EmploymentType = "Full-time",
                WorkLocation = "Hyderabad HQ, India",
                WorkStatus = "Active",
                IsActive = true
            };
            wsMainHr.PasswordHash = hasher.HashPassword(wsMainHr, "Hr@123");

            db.Employees.Add(wsMainHr);
            await db.SaveChangesAsync();

            company1.MainHrEmployeeId = wsMainHr.Id;

            db.EmployeeRoles.AddRange(
                new EmployeeRole { EmployeeId = wsMainHr.Id, RoleId = roleByCode[SystemRoleCodes.EmpHrAdmin].Id, AssignedDepartmentId = deptByCode["HR"].Id, IsPrimary = true },
                new EmployeeRole { EmployeeId = wsMainHr.Id, RoleId = roleByCode[SystemRoleCodes.EmpOrgAdmin].Id, AssignedDepartmentId = deptByCode["HR"].Id, IsPrimary = false }
            );

            await db.SaveChangesAsync();
        }

        private static async Task SeedApprovalWorkflowsAsync(AppDbContext db)
        {
            if (await db.ApprovalWorkflows.AnyAsync()) return;

            var hrAdminRole = await db.Roles.FirstOrDefaultAsync(r => r.Code == SystemRoleCodes.EmpHrAdmin)
                ?? await db.Roles.FirstOrDefaultAsync();
            var teamLeadRole = await db.Roles.FirstOrDefaultAsync(r => r.Code == SystemRoleCodes.EmpTeamLead)
                ?? hrAdminRole;

            var workflowSpecs = new (string Name, string Module, string Description)[]
            {
                ("Standard Leave Request Workflow", PermissionModules.Leave, "Multi-level leave approval: Reporting Manager then HR sign-off"),
                ("Resignation Review Workflow", "Resignation Request", "Multi-stage resignation processing: Manager then HR exit approval"),
                ("Appraisal & Salary Review Workflow", "Appraisal & Salary Review", "Hike & performance evaluation: Manager review and HR confirmation"),
                ("Promotion Request Workflow", "Promotion Request", "Elevation in rank & title: Manager recommendation and HR sign-off"),
                ("Hardware & Asset Provisioning", "Hardware / Asset", "Internal IT hardware request: Team Lead approval and fulfillment"),
                ("IT & System Access Workflow", "IT & System Access", "Security, database, and cloud IAM credentials: Lead & Admin approval"),
                ("Department Transfer Workflow", "Department Transfer", "Cross-department relocation: Origin manager and HR sign-off"),
                ("Work From Home Workflow", "Work From Home", "Hybrid and remote work approvals: Direct manager approval"),
                ("Expense Reimbursement Workflow", "Expense Reimbursement", "Travel and business expense review: Manager and Accounts sign-off"),
                ("Software License Workflow", "Software License", "Engineering SaaS and IDE seat licenses: Team Lead approval"),
                ("Office Supplies & Ergonomics", "Office Supplies & Ergonomics", "Workstation accessories and ergonomics: Team Lead approval")
            };

            foreach (var spec in workflowSpecs)
            {
                var wf = new ApprovalWorkflow
                {
                    Id = Guid.NewGuid(),
                    Name = spec.Name,
                    Module = spec.Module,
                    Description = spec.Description,
                    IsActive = true
                };

                wf.Steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    WorkflowId = wf.Id,
                    StepOrder = 1,
                    StepName = "Reporting Manager Review",
                    RequiredRoleId = teamLeadRole?.Id ?? Guid.Empty
                });

                wf.Steps.Add(new ApprovalStep
                {
                    Id = Guid.NewGuid(),
                    WorkflowId = wf.Id,
                    StepOrder = 2,
                    StepName = "HR Final Sign-Off",
                    RequiredRoleId = hrAdminRole?.Id ?? Guid.Empty
                });

                db.ApprovalWorkflows.Add(wf);
            }

            await db.SaveChangesAsync();
        }
    }
}
