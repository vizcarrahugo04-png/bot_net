using System.Diagnostics;
using bot_net.Models;
using bot_net.Services;
using Microsoft.AspNetCore.Mvc;

namespace bot_net.Controllers;

public sealed class HomeController(GoogleSheetService sheetService, IGmailService gmailService) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(new LoginViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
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

        var resultado = await sheetService.VerificarClienteAsync(celular);
        var status = resultado.GetValueOrDefault("status", "error")?.ToString() ?? "error";
        var msg = resultado.GetValueOrDefault("msg", "No fue posible verificar la membresía.")?.ToString()
            ?? "No fue posible verificar la membresía.";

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
    public IActionResult VerCodigo()
    {
        if (!string.Equals(HttpContext.Session.GetString("ClienteVerificado"), "true", StringComparison.Ordinal))
        {
            return RedirectToAction(nameof(Index));
        }

        if (MembresiaVencida())
        {
            HttpContext.Session.Clear();
            TempData["Msg"] = "Tu membresía vence hoy o está vencida. Renueva para consultar tu correo.";
            return RedirectToAction(nameof(Bloqueo));
        }

        ViewData["AvisoRenovacion"] = TempData["AvisoRenovacion"];

        return View(new ConsultaCorreoViewModel());
    }

    [HttpGet("/Bloqueo")]
    public IActionResult Bloqueo()
    {
        ViewBag.Msg = TempData["Msg"]?.ToString() ?? "El acceso no está autorizado.";
        return View();
    }

    [HttpGet("/Alerta")]
    public IActionResult Alerta()
    {
        ViewBag.Msg = TempData["Msg"]?.ToString() ?? "La membresía no permite el acceso.";
        return View();
    }

    [HttpPost("/Consultar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Consultar(ConsultaCorreoViewModel model, CancellationToken cancellationToken)
    {
        if (!string.Equals(HttpContext.Session.GetString("ClienteVerificado"), "true", StringComparison.Ordinal))
        {
            return RedirectToAction(nameof(Index));
        }

        if (MembresiaVencida())
        {
            HttpContext.Session.Clear();
            TempData["Msg"] = "Tu membresía vence hoy o está vencida. Renueva para consultar tu correo.";
            return RedirectToAction(nameof(Bloqueo));
        }

        if (!ModelState.IsValid)
        {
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
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return View("VerCodigo", model);
        }
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    private void ActivarSesionCliente(IReadOnlyDictionary<string, object> resultado, string celular)
    {
        HttpContext.Session.SetString("ClienteVerificado", "true");
        HttpContext.Session.SetString("ClienteCelular", resultado.GetValueOrDefault("celular")?.ToString() ?? celular);
        HttpContext.Session.SetString("EstadoSuscripcion", "Activa");
        if (resultado.GetValueOrDefault("fecha_vencimiento") is DateTime fechaCorte)
        {
            HttpContext.Session.SetString("FechaCorte", fechaCorte.ToString("O"));
        }
    }

    private bool MembresiaVencida()
        => DateTime.TryParse(HttpContext.Session.GetString("FechaCorte"), out var fechaCorte)
            && (fechaCorte.Date - DateTime.Now.Date).Days <= 0;
}