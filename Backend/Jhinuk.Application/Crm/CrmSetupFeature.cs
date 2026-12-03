using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

// ---- DTOs

public sealed record LeadStatusDto(Guid Id, string Code, string Name, string? NameBn, string Color, int SortOrder, bool IsDefault, bool IsWon,
    bool IsClosed, bool IsActive, int LeadCount);
public sealed record LeadStatusInput(string Name, string? NameBn, string Color, int SortOrder, bool IsDefault, bool IsWon, bool IsClosed, bool IsActive);
public sealed record LeadSourceDto(Guid Id, string Code, string Name, string Icon, string Color, int SortOrder, bool IsActive, int LeadCount);
public sealed record LeadSourceInput(string Name, string Icon, string Color, int SortOrder, bool IsActive);
public sealed record AssignableUserDto(Guid Id, string FullName, string? AvatarUrl, string? Designation, int OpenLeads);

/// <summary>Everything the CRM screens need for dropdowns, loaded once.</summary>
public sealed record CrmLookupsDto(IReadOnlyList<LeadStatusDto> Statuses, IReadOnlyList<LeadSourceDto> Sources,
    IReadOnlyList<AssignableUserDto> Users, IReadOnlyList<string> Tags);

// ---- Requests

public sealed record GetCrmLookupsQuery : IRequest<CrmLookupsDto>;
public sealed record ListLeadStatusesQuery : IRequest<IReadOnlyList<LeadStatusDto>>;
public sealed record SaveLeadStatusCommand(Guid? Id, LeadStatusInput Input) : IRequest<LeadStatusDto>;
public sealed record DeleteLeadStatusCommand(Guid Id) : IRequest;
public sealed record ListLeadSourcesQuery : IRequest<IReadOnlyList<LeadSourceDto>>;
public sealed record SaveLeadSourceCommand(Guid? Id, LeadSourceInput Input) : IRequest<LeadSourceDto>;
public sealed record DeleteLeadSourceCommand(Guid Id) : IRequest;
public sealed record ListAssignableUsersQuery : IRequest<IReadOnlyList<AssignableUserDto>>;

public sealed class SaveLeadStatusValidator : AbstractValidator<SaveLeadStatusCommand>
{
    public SaveLeadStatusValidator()
    {
        RuleFor(x => x.Input.Name).NotEmpty().MaximumLength(60).OverridePropertyName("name");
        RuleFor(x => x.Input.NameBn).MaximumLength(60).OverridePropertyName("nameBn");
        RuleFor(x => x.Input.Color).Matches("^#[0-9A-Fa-f]{6}$").WithMessage("Use a hex colour such as #2563eb.").OverridePropertyName("color");
        RuleFor(x => x.Input).Must(i => !i.IsWon || i.IsClosed).WithMessage("A won status is also closed.").OverridePropertyName("isClosed");
    }
}

public sealed class SaveLeadSourceValidator : AbstractValidator<SaveLeadSourceCommand>
{
    public SaveLeadSourceValidator()
    {
        RuleFor(x => x.Input.Name).NotEmpty().MaximumLength(60).OverridePropertyName("name");
        RuleFor(x => x.Input.Icon).NotEmpty().MaximumLength(60).OverridePropertyName("icon");
        RuleFor(x => x.Input.Color).Matches("^#[0-9A-Fa-f]{6}$").WithMessage("Use a hex colour such as #2563eb.").OverridePropertyName("color");
    }
}

public sealed class CrmSetupHandlers(IApplicationDbContext db, CrmAccess access) :
    IRequestHandler<GetCrmLookupsQuery, CrmLookupsDto>,
    IRequestHandler<ListLeadStatusesQuery, IReadOnlyList<LeadStatusDto>>,
    IRequestHandler<SaveLeadStatusCommand, LeadStatusDto>,
    IRequestHandler<DeleteLeadStatusCommand>,
    IRequestHandler<ListLeadSourcesQuery, IReadOnlyList<LeadSourceDto>>,
    IRequestHandler<SaveLeadSourceCommand, LeadSourceDto>,
    IRequestHandler<DeleteLeadSourceCommand>,
    IRequestHandler<ListAssignableUsersQuery, IReadOnlyList<AssignableUserDto>>
{
    public async Task<CrmLookupsDto> Handle(GetCrmLookupsQuery request, CancellationToken ct) => new(
        await Handle(new ListLeadStatusesQuery(), ct),
        await Handle(new ListLeadSourcesQuery(), ct),
        await Handle(new ListAssignableUsersQuery(), ct),
        await db.Leads.AsNoTracking().Where(l => !l.IsDeleted).SelectMany(l => l.Tags).Distinct().OrderBy(t => t).Take(200).ToListAsync(ct));

    public async Task<IReadOnlyList<LeadStatusDto>> Handle(ListLeadStatusesQuery request, CancellationToken ct) =>
        await db.LeadStatuses.AsNoTracking().OrderBy(s => s.SortOrder)
            .Select(s => new LeadStatusDto(s.Id, s.Code, s.Name, s.NameBn, s.Color, s.SortOrder, s.IsDefault, s.IsWon, s.IsClosed, s.IsActive,
                db.Leads.Count(l => l.StatusId == s.Id && !l.IsDeleted)))
            .ToListAsync(ct);

    public async Task<LeadStatusDto> Handle(SaveLeadStatusCommand request, CancellationToken ct)
    {
        var input = request.Input;
        LeadStatus status;
        if (request.Id is { } id)
            status = await db.LeadStatuses.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Status", id);
        else
        {
            status = new LeadStatus { Code = await UniqueCodeAsync(input.Name, db.LeadStatuses.Select(s => s.Code), ct) };
            db.LeadStatuses.Add(status);
        }

        status.Name = input.Name.Trim();
        status.NameBn = string.IsNullOrWhiteSpace(input.NameBn) ? null : input.NameBn.Trim();
        status.Color = input.Color;
        status.SortOrder = input.SortOrder;
        status.IsWon = input.IsWon;
        status.IsClosed = input.IsClosed || input.IsWon;
        status.IsActive = input.IsActive;
        if (input.IsDefault)
        {
            if (!input.IsActive || status.IsClosed) throw RequestValidationException.For("isDefault", "The default status must be active and open.");
            await db.LeadStatuses.Where(s => s.Id != status.Id && s.IsDefault).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDefault, false), ct);
        }
        else if (status.IsDefault)
            throw RequestValidationException.For("isDefault", "Make another status the default first.");
        status.IsDefault = input.IsDefault;

        await db.SaveChangesAsync(ct);
        return (await Handle(new ListLeadStatusesQuery(), ct)).First(s => s.Id == status.Id);
    }

    public async Task Handle(DeleteLeadStatusCommand request, CancellationToken ct)
    {
        var status = await db.LeadStatuses.FirstOrDefaultAsync(s => s.Id == request.Id, ct) ?? throw new NotFoundException("Status", request.Id);
        if (status.IsDefault) throw new ConflictException("status.default", "The default status cannot be deleted.");
        if (await db.Leads.AnyAsync(l => l.StatusId == status.Id, ct) || await db.LeadActivities.AnyAsync(a => a.FromStatusId == status.Id || a.ToStatusId == status.Id, ct))
            throw new ConflictException("status.in_use", "This status is used by leads. Deactivate it instead.");
        db.LeadStatuses.Remove(status);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<LeadSourceDto>> Handle(ListLeadSourcesQuery request, CancellationToken ct) =>
        await db.LeadSources.AsNoTracking().OrderBy(s => s.SortOrder)
            .Select(s => new LeadSourceDto(s.Id, s.Code, s.Name, s.Icon, s.Color, s.SortOrder, s.IsActive,
                db.Leads.Count(l => l.SourceId == s.Id && !l.IsDeleted)))
            .ToListAsync(ct);

    public async Task<LeadSourceDto> Handle(SaveLeadSourceCommand request, CancellationToken ct)
    {
        var input = request.Input;
        LeadSource source;
        if (request.Id is { } id)
            source = await db.LeadSources.FirstOrDefaultAsync(s => s.Id == id, ct) ?? throw new NotFoundException("Source", id);
        else
        {
            source = new LeadSource { Code = await UniqueCodeAsync(input.Name, db.LeadSources.Select(s => s.Code), ct) };
            db.LeadSources.Add(source);
        }
        source.Name = input.Name.Trim();
        source.Icon = input.Icon.Trim();
        source.Color = input.Color;
        source.SortOrder = input.SortOrder;
        source.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);
        return (await Handle(new ListLeadSourcesQuery(), ct)).First(s => s.Id == source.Id);
    }

    public async Task Handle(DeleteLeadSourceCommand request, CancellationToken ct)
    {
        var source = await db.LeadSources.FirstOrDefaultAsync(s => s.Id == request.Id, ct) ?? throw new NotFoundException("Source", request.Id);
        if (await db.Leads.AnyAsync(l => l.SourceId == source.Id, ct))
            throw new ConflictException("source.in_use", "This source is used by leads. Deactivate it instead.");
        db.LeadSources.Remove(source);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Active employees who can work on leads. Moderators only see themselves unless they can assign.</summary>
    public async Task<IReadOnlyList<AssignableUserDto>> Handle(ListAssignableUsersQuery request, CancellationToken ct)
    {
        var leadPermission = Permissions.Crm.LeadsView;
        var users = db.Users.AsNoTracking().Where(u => u.IsActive && u.UserType == UserType.Employee
            && (db.UserRoles.Any(ur => ur.UserId == u.Id && db.RolePermissions.Any(rp => rp.RoleId == ur.RoleId && rp.Permission.Code == leadPermission))
                || db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.SuperAdmin))
                || db.UserPermissions.Any(up => up.UserId == u.Id && up.Permission.Code == leadPermission)));
        if (!await access.HasAsync(Permissions.Crm.LeadsAssign, ct) && !await access.CanViewAllAsync(ct))
        {
            var me = access.UserId;
            users = users.Where(u => u.Id == me);
        }
        return await users.OrderBy(u => u.FullName)
            .Select(u => new AssignableUserDto(u.Id, u.FullName, u.AvatarUrl, u.Designation,
                db.Leads.Count(l => l.AssignedToId == u.Id && !l.IsDeleted && !l.Status.IsClosed)))
            .ToListAsync(ct);
    }

    private static async Task<string> UniqueCodeAsync(string name, IQueryable<string> existing, CancellationToken ct)
    {
        var baseCode = new string(name.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        if (baseCode.Length == 0) baseCode = "item";
        if (baseCode.Length > 40) baseCode = baseCode[..40];
        var codes = await existing.Where(c => c.StartsWith(baseCode)).ToListAsync(ct);
        var code = baseCode;
        for (var i = 2; codes.Contains(code); i++) code = $"{baseCode}-{i}";
        return code;
    }
}
