using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TakeGift.Filters;

/// <summary>
/// A form opened before the app restarted, or after an expired session cookie, can carry a stale
/// antiforgery token. Instead of a bare 400 page (which reload repeats), send the browser back to
/// the same page with a notice, so it receives a fresh token.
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
