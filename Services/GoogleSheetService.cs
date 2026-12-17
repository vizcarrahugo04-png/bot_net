using System.Globalization;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace bot_net.Services;

public sealed class GoogleSheetOptions
{
    public const string SectionName = "GoogleSheet";
    public string CsvUrl { get; set; } = string.Empty;
}

public sealed record ClienteSheetRow(string Celular, DateTime Corte, string? Correo = null);

public sealed class GoogleSheetService(
    HttpClient httpClient,
    IOptions<GoogleSheetOptions> options,
    IMemoryCache cache,
    ILogger<GoogleSheetService> logger)
{
    private const int DiasAvisoProximo = 3;
    private static readonly TimeSpan VigenciaCache = TimeSpan.FromMinutes(2);
    private readonly GoogleSheetOptions settings = options.Value;

    public static string NormalizarCelular(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return string.Empty;
        }

        var limpio = valor.Trim();
        if (limpio.EndsWith(".0", StringComparison.Ordinal))
        {
            limpio = limpio[..^2];
        }

        var digits = new string(limpio.Where(char.IsDigit).ToArray());
        return digits.Length <= 9 ? digits : digits[^9..];
    }

    public async Task<IReadOnlyList<ClienteSheetRow>> LeerClientesAsync(
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.CsvUrl))
        {
            throw new InvalidOperationException("No se configuró la URL CSV de Google Sheets.");
        }

        var cacheKey = $"clientes-sheet:{settings.CsvUrl}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<ClienteSheetRow>? cached) && cached is not null)
        {
            return cached;
        }

        using var response = await httpClient.GetAsync(settings.CsvUrl, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Google Sheets respondió con HTTP {(int)response.StatusCode}. Verifica que la hoja esté publicada como CSV.");
        }

        var csv = await response.Content.ReadAsStringAsync(cancellationToken);
        var contentStart = csv.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        if (contentStart.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase)
            || contentStart.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Google Sheets devolvió una página HTML en lugar de un CSV. Usa una URL con /export?format=csv y verifica que la hoja esté publicada o accesible.");
        }

        var rows = ParseCsv(csv);
        var headerRowIndex = FindHeaderRow(rows);
        if (headerRowIndex < 0)
        {
            throw new InvalidOperationException(
                "No se encontró una fila de encabezados con 'celular' y 'CORTE' (o 'vencimiento'). Revisa los nombres de las columnas del Google Sheet.");
        }

        var rawHeaders = rows[headerRowIndex];
        var headers = rawHeaders.Select(NormalizeHeader).ToArray();
        var celularIndex = FindColumn(headers, "celular");
        var corteIndex = FindColumn(headers, "corte", "vencimiento", "fechadevencimiento", "fechacorte");
        var correoIndex = FindColumn(headers, "correo", "email", "correoelectronico");
        if (celularIndex < 0 || corteIndex < 0)
        {
            var detectedHeaders = string.Join(", ", rawHeaders.Select((header, index) =>
                $"[{index}] '{header}' -> '{headers[index]}'"));
            throw new InvalidOperationException(
                $"No se encontraron las columnas 'celular' y 'CORTE' (o 'vencimiento') en la fila {headerRowIndex + 1}. " +
                $"Encabezados detectados: {detectedHeaders}");
        }

        var clientes = new List<ClienteSheetRow>();
        foreach (var row in rows.Skip(headerRowIndex + 1))
        {
            if (celularIndex >= row.Count || corteIndex >= row.Count)
            {
                continue;
            }

            var celular = NormalizarCelular(row[celularIndex]);
            if (celular.Length != 9 || !TryParseDate(row[corteIndex], out var corte))
            {
                continue;
            }

            var correo = correoIndex >= 0 && correoIndex < row.Count
                ? row[correoIndex].Trim()
                : null;

            if (!string.IsNullOrWhiteSpace(correo)
                && !System.Net.Mail.MailAddress.TryCreate(correo, out _))
            {
                correo = null;
            }

            clientes.Add(new ClienteSheetRow(celular, corte.Date, correo));
        }

        cache.Set(cacheKey, clientes, VigenciaCache);
        return clientes;
    }

    public async Task<Dictionary<string, object>> VerificarClienteAsync(
        string celular,
        CancellationToken cancellationToken = default)
    {
        var celularNormalizado = NormalizarCelular(celular);
        if (celularNormalizado.Length != 9)
        {
            return Resultado("denegado", "El número de celular no tiene un formato válido.", celularNormalizado);
        }

        try
        {
            var clientes = await LeerClientesAsync(cancellationToken);
            var cliente = clientes.FirstOrDefault(item => item.Celular == celularNormalizado);
            if (cliente is null)
            {
                return Resultado("denegado", "No se encontró una membresía asociada al celular indicado.", celularNormalizado);
            }

            var diasRestantes = (cliente.Corte.Date - FechaPeru.Hoy).Days;
            var status = diasRestantes < 0
                ? "vencido"
                : diasRestantes <= DiasAvisoProximo
                    ? "aviso_proximo"
                    : "ok";

            var mensaje = status switch
            {
                "ok" => "Membresía activa.",
                "aviso_proximo" when diasRestantes == 0 =>
                    "Tu membresía vence hoy. Renueva para continuar consultando tu correo.",
                "aviso_proximo" =>
                    $"Tu membresía vence en {diasRestantes} día(s). Renueva a tiempo para no perder el acceso.",
                _ => "Tu membresía está vencida. Renueva para recuperar el acceso."
            };

            var resultado = Resultado(status, mensaje, celularNormalizado);
            resultado["fecha_vencimiento"] = cliente.Corte;

            if (!string.IsNullOrWhiteSpace(cliente.Correo))
            {
                resultado["correo"] = cliente.Correo;
            }

            return resultado;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Resultado("error", "La consulta de la membresía tardó demasiado. Inténtalo nuevamente.", celularNormalizado);
        }
        catch (HttpRequestException)
        {
            return Resultado("error", "No fue posible descargar el CSV de Google Sheets.", celularNormalizado);
        }
        catch (FormatException)
        {
            return Resultado("error", "El contenido del CSV no tiene un formato válido.", celularNormalizado);
        }
        catch (InvalidOperationException exception)
        {
            return Resultado("error", exception.Message, celularNormalizado);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error inesperado al verificar la membresía.");
            return Resultado(
                "error",
                "No se pudo verificar la membresía. Inténtalo nuevamente.",
                celularNormalizado);
        }
    }

    private static Dictionary<string, object> Resultado(string status, string msg, string celular)
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["status"] = status,
            ["msg"] = msg,
            ["celular"] = celular
        };

    private static int FindColumn(IReadOnlyList<string> headers, params string[] names)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            if (names.Contains(headers[index], StringComparer.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindHeaderRow(IReadOnlyList<List<string>> rows)
    {
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var normalizedHeaders = rows[rowIndex].Select(NormalizeHeader).ToArray();
            var hasPhoneColumn = FindColumn(normalizedHeaders, "celular") >= 0;
            var hasExpirationColumn = FindColumn(
                normalizedHeaders,
                "corte",
                "vencimiento",
                "fechadevencimiento",
                "fechacorte") >= 0;

            if (hasPhoneColumn && hasExpirationColumn)
            {
                return rowIndex;
            }
        }

        return -1;
    }

    private static string NormalizeHeader(string value)
        => new string(value.Trim().Trim('\uFEFF').Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static bool TryParseDate(string value, out DateTime date)
    {
        var formats = new[] { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "MM/dd/yyyy", "M/d/yyyy" };
        return DateTime.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date)
            || DateTime.TryParse(value.Trim(), CultureInfo.CurrentCulture, DateTimeStyles.None, out date);
    }

    private static List<List<string>> ParseCsv(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;

        for (var index = 0; index < csv.Length; index++)
        {
            var character = csv[index];
            if (character == '"')
            {
                if (quoted && index + 1 < csv.Length && csv[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (character == ',' && !quoted)
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if ((character == '\n' || character == '\r') && !quoted)
            {
                if (character == '\r' && index + 1 < csv.Length && csv[index + 1] == '\n')
                {
                    index++;
                }

                row.Add(field.ToString());
                field.Clear();
                if (row.Any(value => !string.IsNullOrWhiteSpace(value)))
                {
                    rows.Add(row);
                }
                row = new List<string>();
            }
            else
            {
                field.Append(character);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }
}
