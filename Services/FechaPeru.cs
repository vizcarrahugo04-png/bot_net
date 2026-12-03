namespace bot_net.Services;

/// <summary>
/// Fechas del negocio en hora de Perú, independientemente de la zona del servidor.
/// </summary>
public static class FechaPeru
{
    private static readonly TimeZoneInfo Zona = ResolverZona();

    public static DateTime Hoy => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zona).Date;

    private static TimeZoneInfo ResolverZona()
    {
        foreach (var id in new[] { "America/Lima", "SA Pacific Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zona))
            {
                return zona;
            }
        }

        // Perú no aplica horario de verano: UTC-5 todo el año.
        return TimeZoneInfo.CreateCustomTimeZone("PET", TimeSpan.FromHours(-5), "Perú", "Perú");
    }
}
