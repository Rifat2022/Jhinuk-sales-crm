using Jhinuk.Domain.Common;

namespace Jhinuk.Domain.Crm;

/// <summary>Pipeline stage of a lead (New, Has spoken, Prospect, High priority, Hold, Junk, Client...). Admin-configurable.</summary>
public sealed class LeadStatus : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? NameBn { get; set; }
    /// <summary>Hex colour used for chips and the pipeline board.</summary>
    public string Color { get; set; } = "#64748b";
    public int SortOrder { get; set; }
    /// <summary>Status given to new leads.</summary>
    public bool IsDefault { get; set; }
    /// <summary>The lead became a customer (client).</summary>
    public bool IsWon { get; set; }
    /// <summary>No further work expected (client, junk, lost). Closed leads are hidden from "my work" lists.</summary>
    public bool IsClosed { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Where a lead came from: Facebook, Instagram, Google, TikTok, website, reference...</summary>
public sealed class LeadSource : Entity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "pi pi-globe";
    public string Color { get; set; } = "#64748b";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Lead : SoftDeletableEntity
{
    /// <summary>Contact person or customer name.</summary>
    public string Name { get; private set; } = string.Empty;
    /// <summary>Business / page / shop name.</summary>
    public string? BusinessName { get; set; }
    public string? PageUrl { get; set; }
    public string? Website { get; set; }
    public string? Phone { get; private set; }
    public string? AlternatePhone { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; private set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Category { get; set; }
    public long? FollowersCount { get; set; }
    public long? LikesCount { get; set; }
    public int? PostsCount { get; set; }
    public decimal? Rating { get; set; }
    public decimal? EstimatedValue { get; set; }
    public string? Notes { get; set; }
    public List<string> Tags { get; set; } = [];

    public Guid SourceId { get; set; }
    public LeadSource Source { get; set; } = null!;
    /// <summary>Free text: who referred, which campaign, which Apify actor...</summary>
    public string? SourceDetail { get; set; }

    public Guid StatusId { get; private set; }
    public LeadStatus Status { get; private set; } = null!;
    public DateTimeOffset StatusChangedAt { get; private set; }

    public Guid? AssignedToId { get; private set; }
    public DateTimeOffset? AssignedAt { get; private set; }

    public DateTimeOffset? LastContactedAt { get; set; }
    /// <summary>Earliest open follow-up; kept in sync by the follow-up handlers for fast "due today" lists.</summary>
    public DateTimeOffset? NextFollowUpAt { get; set; }
    public DateTimeOffset? ConvertedAt { get; private set; }

    // ---- Normalised values for duplicate detection
    public string? PhoneNormalized { get; private set; }
    public string? PageUrlNormalized { get; private set; }
    public string? EmailNormalized { get; private set; }

    /// <summary>Id of the record in the external system it was imported from (e.g. Apify dataset item).</summary>
    public string? ExternalId { get; set; }
    public Guid? ImportJobId { get; set; }
    /// <summary>Original scraped JSON, kept for reference.</summary>
    public string? RawData { get; set; }

    public List<LeadActivity> Activities { get; } = [];
    public List<FollowUp> FollowUps { get; } = [];

    private Lead() { }

    public static Lead Create(string name, Guid sourceId, LeadStatus status, DateTimeOffset now)
    {
        var lead = new Lead { SourceId = sourceId, StatusChangedAt = now };
        lead.Rename(name);
        lead.StatusId = status.Id;
        if (status.IsWon) lead.ConvertedAt = now;
        return lead;
    }

    public void Rename(string name) => Name = Guard.NotEmpty(name, "Name", 200);

    public void SetContact(string? phone, string? email, string? pageUrl)
    {
        Phone = Guard.Optional(phone, "Phone", 40);
        Email = Guard.Optional(email, "Email", 256);
        PageUrl = Guard.Optional(pageUrl, "Page link", 1000);
        PhoneNormalized = ContactNormalizer.Phone(Phone);
        EmailNormalized = ContactNormalizer.Email(Email);
        PageUrlNormalized = ContactNormalizer.Url(PageUrl);
    }

    /// <summary>Moves the lead to another stage and returns the timeline entry, or null if nothing changed.</summary>
    public LeadActivity? ChangeStatus(LeadStatus status, Guid? userId, DateTimeOffset now, string? note = null)
    {
        if (!status.IsActive) throw new DomainException("lead.status_inactive", $"Status '{status.Name}' is no longer in use.");
        if (status.Id == StatusId) return null;

        var from = StatusId;
        StatusId = status.Id;
        StatusChangedAt = now;
        ConvertedAt = status.IsWon ? ConvertedAt ?? now : null;

        var activity = LeadActivity.Create(Id, ActivityType.StatusChange, userId, now, note);
        activity.FromStatusId = from;
        activity.ToStatusId = status.Id;
        Activities.Add(activity);
        return activity;
    }

    public LeadActivity? AssignTo(Guid? userId, string? assigneeName, Guid? byUserId, DateTimeOffset now)
    {
        if (userId == AssignedToId) return null;
        AssignedToId = userId;
        AssignedAt = userId is null ? null : now;
        var activity = LeadActivity.Create(Id, ActivityType.Assignment, byUserId, now,
            userId is null ? "Unassigned" : $"Assigned to {assigneeName}");
        Activities.Add(activity);
        return activity;
    }

    public void RecordContact(DateTimeOffset at)
    {
        if (LastContactedAt is null || at > LastContactedAt) LastContactedAt = at;
    }
}

public enum ActivityType
{
    Note = 0,
    Call = 1,
    WhatsApp = 2,
    Messenger = 3,
    Sms = 4,
    Email = 5,
    Meeting = 6,
    Visit = 7,
    StatusChange = 20,
    Assignment = 21,
    FollowUp = 22,
    System = 30
}

public enum ActivityDirection
{
    Outgoing = 0,
    Incoming = 1
}

public enum ActivityOutcome
{
    None = 0,
    Spoke = 1,
    NoAnswer = 2,
    Busy = 3,
    SwitchedOff = 4,
    WrongNumber = 5,
    Interested = 6,
    NotInterested = 7,
    CallBackLater = 8,
    MessageSent = 9,
    Replied = 10
}

/// <summary>One entry on a lead's timeline: a call, message, meeting, note or system event.</summary>
public sealed class LeadActivity : Entity
{
    public Guid LeadId { get; set; }
    public ActivityType Type { get; set; }
    public ActivityDirection Direction { get; set; }
    public ActivityOutcome Outcome { get; set; }
    public string? Notes { get; set; }
    public int? DurationMinutes { get; set; }
    public Guid? FromStatusId { get; set; }
    public Guid? ToStatusId { get; set; }
    public Guid? FollowUpId { get; set; }
    public Guid? UserId { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public static LeadActivity Create(Guid leadId, ActivityType type, Guid? userId, DateTimeOffset now, string? notes = null) => new()
    {
        LeadId = leadId, Type = type, UserId = userId, OccurredAt = now, CreatedAt = now,
        Notes = Guard.Optional(notes, "Notes", 4000)
    };

    /// <summary>Activities that count as talking to the lead.</summary>
    public bool IsContact => Type is ActivityType.Call or ActivityType.WhatsApp or ActivityType.Messenger or ActivityType.Sms
        or ActivityType.Email or ActivityType.Meeting or ActivityType.Visit;
}

public enum FollowUpType
{
    Call = 0,
    Meeting = 1,
    OnlineMeeting = 2,
    Visit = 3,
    Demo = 4,
    Message = 5,
    Task = 6
}

public enum FollowUpStatus
{
    Scheduled = 0,
    Completed = 1,
    Cancelled = 2,
    Missed = 3
}

/// <summary>A planned call or meeting with a lead. Shown on the calendar and in "today" lists, with reminders.</summary>
public sealed class FollowUp : AuditableEntity
{
    public Guid LeadId { get; set; }
    public Lead Lead { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public FollowUpType Type { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset? EndAt { get; set; }
    public string? Location { get; set; }
    public string? MeetingLink { get; set; }
    public string? Notes { get; set; }
    public Guid AssignedToId { get; set; }
    public FollowUpStatus Status { get; private set; } = FollowUpStatus.Scheduled;
    public int ReminderMinutesBefore { get; set; } = 15;
    public DateTimeOffset? ReminderSentAt { get; set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? Outcome { get; private set; }

    public bool IsOpen => Status == FollowUpStatus.Scheduled;

    public void Complete(string? outcome, DateTimeOffset now)
    {
        if (!IsOpen) throw new DomainException("followup.not_open", "This follow-up is already closed.");
        Status = FollowUpStatus.Completed;
        CompletedAt = now;
        Outcome = Guard.Optional(outcome, "Outcome", 2000);
    }

    public void Cancel(string? reason, DateTimeOffset now)
    {
        if (!IsOpen) throw new DomainException("followup.not_open", "This follow-up is already closed.");
        Status = FollowUpStatus.Cancelled;
        CompletedAt = now;
        Outcome = Guard.Optional(reason, "Reason", 2000);
    }

    public void MarkMissed(DateTimeOffset now)
    {
        if (!IsOpen) return;
        Status = FollowUpStatus.Missed;
        CompletedAt = now;
    }

    public void Reschedule(DateTimeOffset startAt, DateTimeOffset? endAt)
    {
        if (endAt is not null && endAt < startAt)
            throw new DomainException("followup.invalid_time", "The end time must be after the start time.");
        StartAt = startAt;
        EndAt = endAt;
        ReminderSentAt = null;
        if (Status == FollowUpStatus.Missed) Status = FollowUpStatus.Scheduled;
    }
}

public enum ImportKind
{
    Apify = 0,
    File = 1
}

public enum ImportStatus
{
    Pending = 0,
    Running = 1,
    Completed = 2,
    Failed = 3
}

/// <summary>One lead import (an Apify actor run / dataset, or an uploaded CSV/Excel file).</summary>
public sealed class LeadImportJob : Entity
{
    public ImportKind Kind { get; set; }
    public ImportStatus Status { get; set; }
    public Guid SourceId { get; set; }
    /// <summary>Field mapping preset: facebook-pages, instagram-profiles, google-maps, tiktok-profiles, generic.</summary>
    public string Preset { get; set; } = "generic";
    public string? ActorId { get; set; }
    public string? RunId { get; set; }
    public string? DatasetId { get; set; }
    public string? FileName { get; set; }
    public Guid? AssignToId { get; set; }
    public List<string> Tags { get; set; } = [];
    public int Total { get; set; }
    public int Created { get; set; }
    public int Duplicates { get; set; }
    public int Failed { get; set; }
    public string? Error { get; set; }
    public Guid? StartedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
