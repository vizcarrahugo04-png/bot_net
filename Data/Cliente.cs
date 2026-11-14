using System.ComponentModel.DataAnnotations;

namespace bot_net.Data;

public sealed class Cliente
{
    public int Id { get; set; }

    [Required, MaxLength(16)]
    public string Celular { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(320)]
    public string Correo { get; set; } = string.Empty;

    public DateTime FechaVencimiento { get; set; }
}
