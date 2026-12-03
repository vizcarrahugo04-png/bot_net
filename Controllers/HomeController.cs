using System.Diagnostics;
using System.Globalization;
using bot_net.Filters;
using bot_net.Models;
using bot_net.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace bot_net.Controllers;

public sealed class HomeController(
    GoogleSheetService sheetService,
    IGmailService gmailService,
    ILogger<HomeController> logger) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(new LoginViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("consultas")]
    public async Task<IActionResult> Verificar(string celular)
    {
        HttpContext.Session.Clear();
        celular ??= string.Empty;
        var celularNormalizado = GoogleSheetService.NormalizarCelular(celular);

        var contieneCaracteresInvalidos = celular.Any(caracter =>
            !char.IsDigit(caracter) && !"+() .-".Contains(caracter));
        if (contieneCaracteresInvalidos || celularNormalizado.Length != 9)
        {
            TempData["Msg"] = "Ingrese un número de celular válido. Se verificarán sus últimos 9 dígitos.";
            return RedirectToAction(nameof(Bloqueo));
        }

        var resultado = await sheetService.VerificarClienteAsync(celular, HttpContext.RequestAborted);
        var status = resultado.GetValueOrDefault("status", "error")?.ToString() ?? "error";
        var msg = resultado.GetValueOrDefault("msg", "No fue posible verificar la membresía.")?.ToString()
            ?? "No fue posible verificar la membresía.";

        if (status is not ("ok" or "aviso_proximo"))
        {
            logger.LogInformation("Verificación de membresía rechazada con estado {Status}.", status);
        }

        switch (status)
        {
            case "ok":
            case "aviso_proximo":
                ActivarSesionCliente(resultado, celularNormalizado);
                if (status == "aviso_proximo")
                {
                    TempData["AvisoRenovacion"] = msg;
                }

                return RedirectToAction(nameof(VerCodigo));

            case "vencido":
            case "denegado":
            case "error":
            default:
                TempData["Msg"] = msg;
                return RedirectToAction(nameof(Bloqueo));
        }
    }

    [HttpGet("/VerCodigo")]
    [ClienteVerificado]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult VerCodigo()
    {
        if (MembresiaVencida())
        {
            HttpContext.Session.Clear();
            TempData["Msg"] = "Tu membresía está vencida. Renueva para consultar tu correo.";
            return RedirectToAction(nameof(Bloqueo));
        }

        ViewData["AvisoRenovacion"] = TempData["AvisoRenovacion"];

        return View(new ConsultaCorreoViewModel
        {
            Correo = HttpContext.Session.GetString("ClienteCorreo") ?? string.Empty
        });
    }

    [HttpGet("/Bloqueo")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Bloqueo()
    {
        ViewBag.Msg = TempData["Msg"]?.ToString() ?? "El acceso no está autorizado.";
        return View();
    }

    [HttpGet("/Alerta")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Alerta()
    {
        ViewBag.Msg = TempData["Msg"]?.ToString() ?? "La membresía no permite el acceso.";
        return View();
    }

    [HttpPost("/Consultar")]
    [ClienteVerificado]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("consultas")]
    public async Task<IActionResult> Consultar(ConsultaCorreoViewModel model, CancellationToken cancellationToken)
    {
        if (MembresiaVencida())
        {
            HttpContext.Session.Clear();
            TempData["Msg"] = "Tu membresía está vencida. Renueva para consultar tu correo.";
            return RedirectToAction(nameof(Bloqueo));
        }

        if (!ModelState.IsValid)
        {
            return View("VerCodigo", model);
        }

        var correoRegistrado = HttpContext.Session.GetString("ClienteCorreo");
        if (!string.IsNullOrWhiteSpace(correoRegistrado)
            && !string.Equals(correoRegistrado, model.Correo.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(
                string.Empty,
                "El correo no coincide con la membresía verificada.");
            return View("VerCodigo", model);
        }

        try
        {
            var notification = await gmailService.GetLatestNotificationAsync(model.Correo, cancellationToken);
            if (notification is null)
            {
                ViewData["Mensaje"] = "No se encontró una notificación de servicio reciente.";
                return View("VerCodigo", model);
            }

            DateTime? fechaCorte = DateTime.TryParse(
                HttpContext.Session.GetString("FechaCorte"),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var fecha) ? fecha : null;

            return View("Resultado", new ResultadoViewModel(
                HttpContext.Session.GetString("ClienteCelular") ?? "No disponible",
                HttpContext.Session.GetString("EstadoSuscripcion") ?? "No disponible",
                fechaCorte,
                notification.Subject,
                notification.Sender,
                notification.ReceivedAt,
                notification.Summary,
                notification.SupportReference,
                notification.HtmlBody));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "No se pudo consultar la notificación del correo.");
            ModelState.AddModelError(string.Empty, exception.Message);
            return View("VerCodigo", model);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error inesperado al consultar la notificación del correo.");
            ModelState.AddModelError(
                string.Empty,
                "No se pudo consultar la notificación. Inténtalo nuevamente.");
            return View("VerCodigo", model);
        }
    }

    [HttpPost("/Salir")]
    [ValidateAntiForgeryToken]
    public IActionResult Salir()
    {
        HttpContext.Session.Clear();
        return RedirectToAction(nameof(Index));
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    private void ActivarSesionCliente(IReadOnlyDictionary<string, object> resultado, string celular)
    {
        HttpContext.Session.SetString("ClienteVerificado", "true");
        HttpContext.Session.SetString("ClienteCelular", resultado.GetValueOrDefault("celular")?.ToString() ?? celular);
        HttpContext.Session.SetString("EstadoSuscripcion", "Activa");

        var correo = resultado.GetValueOrDefault("correo")?.ToString();
        if (!string.IsNullOrWhiteSpace(correo))
        {
            HttpContext.Session.SetString("ClienteCorreo", correo);
        }

        if (resultado.GetValueOrDefault("fecha_vencimiento") is DateTime fechaCorte)
        {
            HttpContext.Session.SetString("FechaCorte", fechaCorte.ToString("O"));
        }
    }

    private bool MembresiaVencida()
        => DateTime.TryParse(
                HttpContext.Session.GetString("FechaCorte"),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var fechaCorte)
            && fechaCorte.Date < FechaPeru.Hoy;
}