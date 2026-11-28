using System.ComponentModel.DataAnnotations;

namespace bot_net.Models;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "El número de celular es obligatorio.")]
    [RegularExpression(@"^[+0-9() .-]{9,20}$", ErrorMessage = "Ingrese un número de celular válido.")]
    public string Celular { get; set; } = string.Empty;
}

public sealed class ConsultaCorreoViewModel
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Ingrese un correo válido.")]
    public string Correo { get; set; } = string.Empty;

}

public sealed record ResultadoViewModel(
    string Celular,
    string EstadoSuscripcion,
    DateTime? FechaCorte,
    string Asunto,
    string Remitente,
    DateTimeOffset? Recibido,
    string Resumen,
    string Referencia,
    string HtmlBody);
