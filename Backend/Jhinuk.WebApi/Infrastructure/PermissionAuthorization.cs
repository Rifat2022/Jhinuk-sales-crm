using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Jhinuk.Application.Common.Interfaces;

namespace Jhinuk.WebApi.Infrastructure;

/// <summary>Requires the signed-in user to hold a database permission, e.g. [HasPermission("Crm.Leads.Create")].</summary>
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string Prefix = "perm:";

    public HasPermissionAttribute(string permission) => Policy = Prefix + permission;
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(HasPermissionAttribute.Prefix, StringComparison.Ordinal))
            return await base.GetPolicyAsync(policyName);

        return new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(policyName[HasPermissionAttribute.Prefix.Length..]))
            .Build();
    }
}

/// <summary>Checks permissions against the database (cached), so revoked permissions apply immediately.</summary>
public sealed class PermissionHandler(IPermissionService permissions, ICurrentUser currentUser) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (currentUser.UserId is not { } userId) return;
        if (await permissions.HasPermissionAsync(userId, requirement.Permission, CancellationToken.None))
            context.Succeed(requirement);
    }
}
