namespace Jhinuk.Domain.Platform;

public enum AuditCategory
{
    Data = 0,
    Security = 1,
    System = 2
}

public sealed class AuditLog
{
    public long Id { get; set; }
    public AuditCategory Category { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Summary { get; set; }
    /// <summary>JSON of changed properties (old/new) for data changes.</summary>
    public string? Changes { get; set; }
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A typed settings group stored as JSON (see Application/Settings/SettingGroups.cs).</summary>
public sealed class AppSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }
}

public enum NotificationType
{
    Info = 0,
    LeadAssigned = 1,
    FollowUpReminder = 2,
    FollowUpOverdue = 3,
    ImportCompleted = 4
}

/// <summary>In-app notification for one user (bell icon). Mobile push can be added on top later.</summary>
public sealed class Notification
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    /// <summary>Frontend route to open, e.g. /crm/leads/{id}.</summary>
    public string? Link { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
