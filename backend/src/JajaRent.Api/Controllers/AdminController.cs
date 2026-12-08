using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JajaRent.Api.Controllers;

[Authorize(Roles = Roles.Admin)]
public sealed class AdminController(
    AdminService admin,
    IIdentityService identity,
    ICurrentUser user
) : ApiControllerBase
{
    [HttpGet("admin/properties")]
    public Task<Page<PropertyDto>> Properties(
        [FromQuery] PropertyStatus? status,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => admin.Properties(status, page, ct);

    [HttpPost("admin/properties/{propertyId:guid}/approve")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Approve(Guid propertyId, ReasonRequest r, CancellationToken ct)
    {
        await admin.ReviewProperty(propertyId, true, r.Reason, ct);
        return NoContent();
    }

    [HttpPost("admin/properties/{propertyId:guid}/reject")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Reject(Guid propertyId, ReasonRequest r, CancellationToken ct)
    {
        await admin.ReviewProperty(propertyId, false, r.Reason, ct);
        return NoContent();
    }

    [HttpGet("admin/kyc")]
    public Task<Page<KycDto>> Kyc(
        [FromQuery] KycStatus? status,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => admin.Kyc(status, page, ct);

    [HttpPost("admin/kyc/{verificationId:guid}/review")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ReviewKyc(
        Guid verificationId,
        ReviewRequest r,
        CancellationToken ct
    )
    {
        await admin.ReviewKyc(verificationId, r, ct);
        return NoContent();
    }

    [HttpGet("admin/property-documents")]
    public Task<Page<DocumentDto>> Documents(
        [FromQuery] ReviewStatus? status,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => admin.Documents(status, page, ct);

    [HttpPost("admin/property-documents/{documentId:guid}/review")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ReviewDocument(
        Guid documentId,
        ReviewRequest r,
        CancellationToken ct
    )
    {
        await admin.ReviewDocument(documentId, r, ct);
        return NoContent();
    }

    [HttpGet("admin/reports")]
    public Task<Page<ReportDto>> Reports([FromQuery] PageRequest page, CancellationToken ct) =>
        admin.Reports(page, ct);

    [HttpPost("admin/reports/{reportId:guid}/resolve")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Resolve(Guid reportId, ReasonRequest r, CancellationToken ct)
    {
        await admin.Resolve(reportId, r.Reason, ct);
        return NoContent();
    }

    [HttpGet("admin/payments")]
    public Task<Page<PaymentDto>> Payments([FromQuery] PageRequest page, CancellationToken ct) =>
        admin.Payments(page, ct);

    [HttpGet("admin/promotion-packages")]
    public Task<Page<PackageDto>> Packages([FromQuery] PageRequest page, CancellationToken ct) =>
        admin.Packages(page, ct);

    [HttpPost("admin/promotion-packages")]
    public Task<PackageDto> CreatePackage(PackageRequest r, CancellationToken ct) =>
        admin.Package(null, r, ct);

    [HttpPatch("admin/promotion-packages/{packageId:guid}")]
    public Task<PackageDto> UpdatePackage(Guid packageId, PackageRequest r, CancellationToken ct) =>
        admin.Package(packageId, r, ct);

    [HttpGet("admin/users")]
    public Task<Page<UserDto>> Users(
        [FromQuery] PageRequest page,
        [FromQuery] string? search,
        CancellationToken ct
    ) => identity.Users(search, page, ct);

    [HttpPost("admin/users/{userId:guid}/suspension")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Suspend(Guid userId, SuspendRequest r, CancellationToken ct)
    {
        await identity.Suspend(user.Id, userId, r.Suspended, r.Reason, ct);
        return NoContent();
    }
}
