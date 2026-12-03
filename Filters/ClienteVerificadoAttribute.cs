using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace bot_net.Filters;

/// <summary>
/// Exige que el cliente haya verificado su membresía en la sesión actual.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ClienteVerificadoAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var verificado = context.HttpContext.Session.GetString("ClienteVerificado");
        if (!string.Equals(verificado, "true", StringComparison.Ordinal))
        {
            context.Result = new RedirectToActionResult("Index", "Home", null);
        }
    }
}
