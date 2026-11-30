using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Signatures;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Api.Controllers;

/// <summary>Employee administration (Admin only). Employees use <c>/api/me</c> instead.</summary>
[Route("api/employees")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class EmployeesController(EmployeeService employees, SignatureService signatures) : ApiControllerBase
{
    /// <summary>Lists employees with paging, a whitelisted sort, search and filters.</summary>
    /// <remarks>Search matches name, employee number, email or phone; a full National ID also matches exactly.</remarks>
    [HttpGet]
    [ProducesResponseType<PagedResult<EmployeeListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<EmployeeListItem>>> List([FromQuery] EmployeeListQuery query, CancellationToken cancellationToken) =>
        Ok(await employees.ListAsync(query, cancellationToken));

    /// <summary>Employee details, including the full National ID for the edit form.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EmployeeDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EmployeeDetails>> Get(Guid id, CancellationToken cancellationToken) =>
        FromResult(await employees.GetAsync(id, cancellationToken));

    /// <summary>Creates an employee and its account. The temporary password is returned only in this response.</summary>
    [HttpPost]
    [ProducesResponseType<CreateEmployeeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateEmployeeResponse>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var result = await employees.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Employee.Id }, result.Value)
            : Problem(result.Error!);
    }

    /// <summary>Updates an employee. Send the <c>rowVersion</c> from the details response; a stale value returns 409.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<EmployeeDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetails>> Update(Guid id, UpdateEmployeeRequest request, CancellationToken cancellationToken) =>
        FromResult(await employees.UpdateAsync(id, request, cancellationToken));

    /// <summary>Soft-deletes an employee: hidden everywhere, sign-in blocked; attendance and audit history are kept.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        FromResult(await employees.DeleteAsync(id, cancellationToken));

    /// <summary>Activates or deactivates the employee and its account (deactivation signs the user out).</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<EmployeeDetails>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EmployeeDetails>> SetStatus(Guid id, SetEmployeeStatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return FromResult(await employees.SetStatusAsync(id, request.IsActive, cancellationToken));
    }

    /// <summary>Issues a new temporary password, unlocks the account and signs it out everywhere.</summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType<ResetPasswordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResetPasswordResponse>> ResetPassword(Guid id, CancellationToken cancellationToken) =>
        FromResult(await employees.ResetPasswordAsync(id, cancellationToken));

    /// <summary>Uploads or replaces the employee's signature (PNG or JPEG, at most 1 MB and 2000 × 2000 px).</summary>
    [HttpPost("{id:guid}/signature")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SignatureForm.RequestLimitBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = SignatureForm.RequestLimitBytes)]
    [ProducesResponseType<SignatureInfo>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<SignatureInfo>> UploadSignature(Guid id, [FromForm] SignatureForm form, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        if (form.ToUpload() is not { } upload)
        {
            return Problem(SignatureErrors.InvalidFile);
        }

        await using (upload.Content)
        {
            return FromResult(await signatures.UploadForEmployeeAsync(id, upload, cancellationToken));
        }
    }

    /// <summary>The employee's signature as PNG (never cached).</summary>
    [HttpGet("{id:guid}/signature")]
    [Produces("image/png")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSignature(Guid id, CancellationToken cancellationToken) =>
        SignatureFile(await signatures.GetAsync(id, cancellationToken));

    /// <summary>Removes the employee's signature (the employee may then upload or draw one).</summary>
    [HttpDelete("{id:guid}/signature")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveSignature(Guid id, CancellationToken cancellationToken) =>
        FromResult(await signatures.RemoveAsync(id, cancellationToken));

    internal IActionResult SignatureFile(Result<byte[]> result)
    {
        if (result.IsFailure)
        {
            return Problem(result.Error!);
        }

        Response.Headers.CacheControl = "no-store";
        return File(result.Value, "image/png");
    }
}

/// <summary>Multipart form with the signature file.</summary>
public sealed class SignatureForm
{
    /// <summary>Request cap; files between the configured limit (1 MB) and this cap get the specific 413 message.</summary>
    public const long RequestLimitBytes = 4 * 1_048_576;

    /// <summary>PNG or JPEG image.</summary>
    public IFormFile? File { get; set; }

    public SignatureUpload? ToUpload() =>
        File is null || File.Length == 0
            ? null
            : new SignatureUpload(File.OpenReadStream(), File.Length, File.FileName, File.ContentType ?? string.Empty);
}
