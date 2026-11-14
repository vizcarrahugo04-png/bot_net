using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace bot_net.Filters;

public sealed class ClienteVerificadoAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!context.HttpContext.Session.GetInt32("ClienteVerificado").Equals(1))
        {
            context.Result = new RedirectToActionResult("Index", "Home", null);
        }
    }
}
