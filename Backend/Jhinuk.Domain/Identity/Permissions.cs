namespace Jhinuk.Domain.Identity;

public sealed record PermissionDefinition(string Code, string Name, string Module, string Group, string? Description = null);

/// <summary>
/// Every permission the system knows. The seeder syncs this list into the database; roles get permissions
/// from the database, so admins can change role access without a deploy. New business modules add a nested
/// class here and register it in <see cref="All"/>.
/// </summary>
public static class Permissions
{
    public static class Dashboard
    {
        public const string View = "Dashboard.View";
    }

    public static class Users
    {
        public const string View = "Users.View";
        public const string Create = "Users.Create";
        public const string Edit = "Users.Edit";
        public const string ManageRoles = "Users.ManageRoles";
        public const string ViewSessions = "Users.ViewSessions";
        public const string RevokeSessions = "Users.RevokeSessions";
    }

    public static class Roles
    {
        public const string View = "Roles.View";
        public const string Manage = "Roles.Manage";
    }

    public static class System
    {
        public const string ViewAudit = "System.ViewAudit";
        public const string ManageSettings = "System.ManageSettings";
        public const string ManageModules = "System.ManageModules";
    }

    public static class Crm
    {
        public const string LeadsView = "Crm.Leads.View";
        /// <summary>See every lead, not only the ones assigned to or created by the user.</summary>
        public const string LeadsViewAll = "Crm.Leads.ViewAll";
        public const string LeadsCreate = "Crm.Leads.Create";
        public const string LeadsEdit = "Crm.Leads.Edit";
        public const string LeadsDelete = "Crm.Leads.Delete";
        public const string LeadsAssign = "Crm.Leads.Assign";
        public const string LeadsImport = "Crm.Leads.Import";
        public const string LeadsExport = "Crm.Leads.Export";
        public const string ActivitiesLog = "Crm.Activities.Log";
        public const string FollowUpsManage = "Crm.FollowUps.Manage";
        public const string Reports = "Crm.Reports.View";
        public const string Setup = "Crm.Setup.Manage";
    }

    public static readonly IReadOnlyList<PermissionDefinition> All =
    [
        new(Dashboard.View, "View dashboard", Modules.Core, "Dashboard"),

        new(Users.View, "View users", Modules.Core, "Users"),
        new(Users.Create, "Create users", Modules.Core, "Users"),
        new(Users.Edit, "Edit users and activate/deactivate", Modules.Core, "Users"),
        new(Users.ManageRoles, "Change user roles and permissions", Modules.Core, "Users"),
        new(Users.ViewSessions, "View login activity and devices", Modules.Core, "Users"),
        new(Users.RevokeSessions, "Sign users out of devices", Modules.Core, "Users"),

        new(Roles.View, "View roles", Modules.Core, "Roles"),
        new(Roles.Manage, "Create, edit and delete roles", Modules.Core, "Roles"),

        new(System.ViewAudit, "View audit log", Modules.Core, "System"),
        new(System.ManageSettings, "Manage settings", Modules.Core, "System"),
        new(System.ManageModules, "Enable or disable modules", Modules.Core, "System"),

        new(Crm.LeadsView, "View own leads", Modules.Crm, "Leads"),
        new(Crm.LeadsViewAll, "View all leads", Modules.Crm, "Leads"),
        new(Crm.LeadsCreate, "Create leads", Modules.Crm, "Leads"),
        new(Crm.LeadsEdit, "Edit leads and change status", Modules.Crm, "Leads"),
        new(Crm.LeadsDelete, "Delete leads", Modules.Crm, "Leads"),
        new(Crm.LeadsAssign, "Assign leads to employees", Modules.Crm, "Leads"),
        new(Crm.LeadsImport, "Import leads (Apify, CSV, Excel)", Modules.Crm, "Leads"),
        new(Crm.LeadsExport, "Export leads", Modules.Crm, "Leads"),
        new(Crm.ActivitiesLog, "Log calls, messages and notes", Modules.Crm, "Activities"),
        new(Crm.FollowUpsManage, "Schedule follow-ups and meetings", Modules.Crm, "Follow-ups"),
        new(Crm.Reports, "View CRM reports", Modules.Crm, "Reports"),
        new(Crm.Setup, "Manage lead statuses and sources", Modules.Crm, "Setup")
    ];

    /// <summary>Default permissions of the built-in roles (SuperAdmin always has everything).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> RoleDefaults = new Dictionary<string, string[]>
    {
        [Identity.Roles.Admin] = All.Select(p => p.Code).ToArray(),
        [Identity.Roles.SalesManager] =
        [
            Dashboard.View, Users.View, Users.ViewSessions,
            Crm.LeadsView, Crm.LeadsViewAll, Crm.LeadsCreate, Crm.LeadsEdit, Crm.LeadsAssign, Crm.LeadsImport,
            Crm.LeadsExport, Crm.ActivitiesLog, Crm.FollowUpsManage, Crm.Reports
        ],
        [Identity.Roles.Moderator] =
        [
            Dashboard.View, Crm.LeadsView, Crm.LeadsCreate, Crm.LeadsEdit, Crm.ActivitiesLog, Crm.FollowUpsManage
        ],
        [Identity.Roles.Customer] = []
    };
}

/// <summary>Business modules. The CRM is the first; more modules plug in the same way.</summary>
public static class Modules
{
    public const string Core = "Core";
    public const string Crm = "Crm";
}

/// <summary>A business module that admins can enable or disable. The frontend builds its menu from this list.</summary>
public sealed class AppModule
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Icon { get; set; } = "pi pi-box";
    public bool IsEnabled { get; set; } = true;
    /// <summary>Core cannot be disabled.</summary>
    public bool IsSystem { get; set; }
    public int SortOrder { get; set; }
}
