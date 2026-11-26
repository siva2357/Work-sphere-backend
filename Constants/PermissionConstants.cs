namespace WorkSphere.API.Constants
{
    public static class PortalTypes
    {
        public const string Hr = "hr";
        public const string Employee = "employee";
    }

    public static class HierarchyTracks
    {
        public const string Employee = "Employee";
        public const string Organization = "Organization";
        public const string Hr = "HR";
    }

    public static class PermissionActions
    {
        public const string View = "View";
        public const string Create = "Create";
        public const string Edit = "Edit";
        public const string Delete = "Delete";
        public const string Approve = "Approve";
        public const string Assign = "Assign";
        public const string Export = "Export";
        public const string Manage = "Manage";

        // Legacy / extended actions preserved for system compatibility
        public const string Reject = "Reject";
        public const string Review = "Review";

        public static readonly string[] All =
        [
            View, Create, Edit, Delete, Approve, Assign, Export, Manage
        ];
    }

    /// <summary>
    /// Fixed 13 Application Modules from Revised Blueprint:
    /// MOD_ATTENDANCE, MOD_DEPARTMENT, MOD_EMPLOYEE, MOD_LEAVE, MOD_RECRUITMENT,
    /// MOD_PAYROLL, MOD_PROJECT, MOD_REPORTS, MOD_SUPPORT, MOD_TASK, MOD_TEAM,
    /// MOD_DOCUMENT, MOD_REQUEST
    /// </summary>
    public static class PermissionModules
    {
        public const string Attendance = "MOD_ATTENDANCE";
        public const string Department = "MOD_DEPARTMENT";
        public const string Departments = "MOD_DEPARTMENT"; // alias
        public const string Employee = "MOD_EMPLOYEE";
        public const string Employees = "MOD_EMPLOYEE"; // alias
        public const string Leave = "MOD_LEAVE";
        public const string Recruitment = "MOD_RECRUITMENT";
        public const string Payroll = "MOD_PAYROLL";
        public const string Project = "MOD_PROJECT";
        public const string Projects = "MOD_PROJECT"; // alias
        public const string Reports = "MOD_REPORTS";
        public const string Support = "MOD_SUPPORT";
        public const string Task = "MOD_TASK";
        public const string Tasks = "MOD_TASK"; // alias
        public const string Team = "MOD_TEAM";
        public const string Teams = "MOD_TEAM"; // alias
        public const string Document = "MOD_DOCUMENT";
        public const string Documents = "MOD_DOCUMENT"; // alias
        public const string Request = "MOD_REQUEST";
        public const string Requests = "MOD_REQUEST"; // alias

        // Legacy aliases mapped cleanly
        public const string Dashboard = "MOD_EMPLOYEE";
        public const string WorkLogs = "MOD_ATTENDANCE";
        public const string Performance = "MOD_EMPLOYEE";
        public const string SalaryStructure = "MOD_PAYROLL";
        public const string Payslips = "MOD_PAYROLL";
        public const string JobOpenings = "MOD_RECRUITMENT";
        public const string Candidates = "MOD_RECRUITMENT";
        public const string Interviews = "MOD_RECRUITMENT";
        public const string Offers = "MOD_RECRUITMENT";
        public const string Onboarding = "MOD_RECRUITMENT";
        public const string Settings = "MOD_DEPARTMENT";
        public const string HrSettings = "MOD_EMPLOYEE";

        public static readonly string[] All =
        [
            Attendance, Department, Employee, Leave,
            Payroll, Project, Reports, Support, Task, Team, Document, Request
        ];

        public static readonly (string Code, string Name, string Description)[] ModuleDefinitions =
        [
            ("MOD_ATTENDANCE",   "Attendance Management",  "Tracking daily clock-in/out, hours, shifts, and regularization"),
            ("MOD_DEPARTMENT",   "Department Management",  "Organization departments, structures, and departmental assignments"),
            ("MOD_EMPLOYEE",     "Employee Directory",     "Employee master records, profiles, lifecycle, and onboarding"),
            ("MOD_LEAVE",        "Leave & Time-Off",       "Leave applications, holiday calendars, policies, and balances"),
            ("MOD_PAYROLL",      "Compensation & Payroll", "Salary breakdown, payroll cycles, deductions, and payslips"),
            ("MOD_PROJECT",      "Project Management",     "Project lifecycle, milestone tracking, and deliverables"),
            ("MOD_REPORTS",      "Analytics & Reporting",  "HR, operational, headcount, performance, and financial analytics"),
            ("MOD_SUPPORT",      "Helpdesk & Support",     "Internal IT, HR, and facilities employee ticketing"),
            ("MOD_TASK",         "Task Orchestration",     "Individual and team task boards, assignments, and sprints"),
            ("MOD_TEAM",         "Team Management",        "Cross-functional teams, pods, and squad allocations"),
            ("MOD_DOCUMENT",     "Document Repository",    "Policies, certifications, letters, and signed HR agreements"),
            ("MOD_REQUEST",      "Self-Service Requests",  "Promotions, transfers, equipment, letter, and expense requests")
        ];
    }

    /// <summary>
    /// Ranked data visibility scopes from narrowest (1) to broadest (6).
    /// </summary>
    public static class DataScopes
    {
        public const string Own = "Own";
        public const string Delegated = "Delegated";
        public const string Team = "Team";
        public const string Project = "Project";
        public const string Department = "Department";
        public const string Organization = "Organization";

        public static int GetRank(string? scope) => scope switch
        {
            Own => 1,
            Delegated => 2,
            Team => 3,
            Project => 4,
            Department => 5,
            Organization => 6,
            _ => 0
        };
    }

    /// <summary>
    /// 23 System Roles as defined in WorkSphere Revised Blueprint.
    /// Standardized with EMP_* codes. Backward-compatible aliases kept for existing controllers.
    /// </summary>
    public static class SystemRoleCodes
    {
        // 23 Revised System Roles
        public const string EmpHrAdmin = "EMP_HR_ADMIN";
        public const string EmpSuperAdmin = "EMP_SUPER_ADMIN";
        public const string EmpOrgAdmin = "EMP_ORG_ADMIN";
        public const string EmpDeptManager = "EMP_DEPT_MANAGER";
        public const string EmpProjectManager = "EMP_PROJECT_MANAGER";
        public const string EmpTeamLead = "EMP_TEAM_LEAD";
        public const string EmpEmployee = "EMP_EMPLOYEE";
        public const string EmpRecruiter = "EMP_RECRUITER";
        public const string EmpHrExecutive = "EMP_HR_EXECUTIVE";
        public const string EmpPayrollAdmin = "EMP_PAYROLL_ADMIN";
        public const string EmpFinanceManager = "EMP_FINANCE_MANAGER";
        public const string EmpAttendanceAdmin = "EMP_ATTENDANCE_ADMIN";
        public const string EmpLeaveAdmin = "EMP_LEAVE_ADMIN";
        public const string EmpRecruitmentManager = "EMP_RECRUITMENT_MANAGER";
        public const string EmpReportsAnalyst = "EMP_REPORTS_ANALYST";
        public const string EmpSupportAgent = "EMP_SUPPORT_AGENT";
        public const string EmpItAdmin = "EMP_IT_ADMIN";
        public const string EmpTaskManager = "EMP_TASK_MANAGER";
        public const string EmpTeamCoordinator = "EMP_TEAM_COORDINATOR";
        public const string EmpDocumentAdmin = "EMP_DOCUMENT_ADMIN";
        public const string EmpRequestApprover = "EMP_REQUEST_APPROVER";
        public const string EmpAuditor = "EMP_AUDITOR";
        public const string EmpDeptCoordinator = "EMP_DEPARTMENT_COORDINATOR";

        // Backward compatibility aliases mapped to new 23 roles
        public const string Cto = "EMP_SUPER_ADMIN";
        public const string DirectorVp = "EMP_ORG_ADMIN";
        public const string EngineeringManager = "EMP_DEPT_MANAGER";
        public const string ProjectManager = "EMP_PROJECT_MANAGER";
        public const string ProductManager = "EMP_TASK_MANAGER";
        public const string SolutionArchitect = "EMP_IT_ADMIN";
        public const string TechnicalLead = "EMP_TEAM_LEAD";
        public const string TeamLead = "EMP_TEAM_LEAD";
        public const string SeniorDeveloper = "EMP_EMPLOYEE";
        public const string Developer = "EMP_EMPLOYEE";
        public const string JuniorDeveloper = "EMP_EMPLOYEE";
        public const string InternTrainee = "EMP_EMPLOYEE";

        public const string Chro = "EMP_HR_ADMIN";
        public const string HrManager = "EMP_HR_ADMIN";
        public const string HrBusinessPartner = "EMP_HR_EXECUTIVE";
        public const string HrOperationsManager = "EMP_HR_ADMIN";
        public const string TalentAcquisitionManager = "EMP_RECRUITMENT_MANAGER";
        public const string PayrollManager = "EMP_PAYROLL_ADMIN";
        public const string HrExecutive = "EMP_HR_EXECUTIVE";
        public const string Recruiter = "EMP_RECRUITER";
        public const string PayrollExecutive = "EMP_PAYROLL_ADMIN";
        public const string HrAssistant = "EMP_HR_EXECUTIVE";
        public const string RecruitmentCoordinator = "EMP_RECRUITER";
    }
}
