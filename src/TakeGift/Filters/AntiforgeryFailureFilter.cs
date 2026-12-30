using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TakeGift.Filters;

/// <summary>
/// Replaces the bare 400 response for failed antiforgery validation: redirects back to the same
/// page with a notice (or HX-Redirect for htmx) so the form reloads with a fresh token.
/// The rejected action is not executed.
/// </summary>
public sealed class AntiforgeryFailureFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not AntiforgeryValidationFailedResult)
        {
            return;
        }

        var request = context.HttpContext.Request;
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILogger<AntiforgeryFailureFilter>>();
        logger.LogWarning("Antiforgery validation failed for {Method} {Path}.", request.Method, request.Path);

        var target = (request.Path.HasValue ? request.Path.Value : "/") + "?notice=expired";
        if (request.Headers.ContainsKey("HX-Request"))
        {
            context.HttpContext.Response.Headers["HX-Redirect"] = target;
            context.Result = new EmptyResult();
            return;
        }

        context.Result = new RedirectResult(target);
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}
