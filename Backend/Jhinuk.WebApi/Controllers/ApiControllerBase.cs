using Asp.Versioning;
using Jhinuk.Application.Common.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jhinuk.WebApi.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    private ISender? _sender;
    protected ISender Mediator => _sender ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    protected static FileContentResult File(ExportFile file) => new(file.Content, file.ContentType) { FileDownloadName = file.FileName };
}

/// <summary>Admin endpoints: permissions are enforced per action with [HasPermission].</summary>
[Authorize]
[Route("api/v{version:apiVersion}/admin/[controller]")]
public abstract class AdminControllerBase : ApiControllerBase;

/// <summary>Sales CRM module endpoints.</summary>
[Authorize]
[Route("api/v{version:apiVersion}/crm/[controller]")]
public abstract class CrmControllerBase : ApiControllerBase;
