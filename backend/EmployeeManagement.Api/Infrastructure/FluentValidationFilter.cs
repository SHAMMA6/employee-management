using System.Text.Json;
using EmployeeManagement.Application.Common;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// Runs the FluentValidation validator of every action argument before the action. Failures become a 400
/// ValidationProblemDetails (<c>code: validation.failed</c>) keyed by camelCase field names, so Angular can map them onto
/// form controls (PLAN §4.3, §6.6).
/// </summary>
public sealed class FluentValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var modelState = new ModelStateDictionary();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                modelState.AddModelError(ToCamelCasePath(failure.PropertyName), failure.ErrorMessage);
            }
        }

        if (modelState.ErrorCount > 0)
        {
            context.Result = ValidationProblem(context.HttpContext, modelState);
            return;
        }

        await next();
    }

    /// <summary>Also used for model-binding failures (malformed JSON, wrong types).</summary>
    public static ObjectResult ValidationProblem(HttpContext httpContext, ModelStateDictionary modelState)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var factory = httpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            httpContext,
            modelState,
            StatusCodes.Status400BadRequest,
            detail: ErrorCodes.ValidationFailedMessage);
        ApiProblems.Enrich(problem, httpContext, ErrorCodes.ValidationFailed);
        return new BadRequestObjectResult(problem) { ContentTypes = { ApiProblems.ContentType } };
    }

    private static string ToCamelCasePath(string propertyPath) =>
        string.Join('.', propertyPath.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
