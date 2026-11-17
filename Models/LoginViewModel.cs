using System.ComponentModel.DataAnnotations;

namespace bot_net.Models;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "El número de celular es obligatorio.")]
    [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "Ingrese entre 9 y 15 dígitos, con un signo + opcional.")]
    public string Celular { get; set; } = string.Empty;
}

public sealed class ConsultaCorreoViewModel
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Ingrese un correo válido.")]
    public string Correo { get; set; } = string.Empty;

    [Display(Name = "Filtro opcional")]
    [StringLength(120, ErrorMessage = "El filtro no puede superar los 120 caracteres.")]
    public string? Filtro { get; set; }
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
