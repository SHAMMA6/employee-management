using EmployeeManagement.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// Thin-controller base: services return <see cref="Result"/>; this maps failures to ProblemDetails with the status from
/// PLAN §6.6 and the error's code and exact message.
/// </summary>
/// <remarks>
/// No class-level [Produces]: it would overwrite the <c>application/problem+json</c> content type of error responses.
/// </remarks>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult Problem(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var status = ApiProblems.StatusFor(error.Type);

        ProblemDetails problem;
        if (error.FieldErrors is { Count: > 0 } fieldErrors)
        {
            var modelState = new ModelStateDictionary();
            foreach (var (field, messages) in fieldErrors)
            {
                foreach (var message in messages)
                {
                    modelState.AddModelError(field, message);
                }
            }

            problem = ProblemDetailsFactory.CreateValidationProblemDetails(
                HttpContext,
                modelState,
                status,
                title: ReasonPhrases.GetReasonPhrase(status),
                detail: error.Message);
        }
        else
        {
            problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, detail: error.Message);
        }

        ApiProblems.Enrich(problem, HttpContext, error.Code);
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { ApiProblems.ContentType } };
    }

    protected ActionResult<T> FromResult<T>(Result<T> result) =>
        result.IsSuccess ? Ok(result.Value) : Problem(result.Error!);

    protected ActionResult FromResult(Result result) =>
        result.IsSuccess ? NoContent() : Problem(result.Error!);
}
