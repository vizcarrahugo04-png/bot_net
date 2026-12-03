using AngleSharp;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using System.Net;
using System.Text.RegularExpressions;

namespace bot_net.Services;

public interface IGmailService
{
    Task<GmailNotification?> GetLatestNotificationAsync(
        string correoConsulta,
        CancellationToken cancellationToken = default);
}

public sealed record GmailNotification(
    string Subject,
    string Sender,
    DateTimeOffset? ReceivedAt,
    string BodyText,
    string Summary,
    string SupportReference,
    string HtmlBody);

public sealed class GmailService(ILogger<GmailService> logger) : IGmailService
{
    private const string ImapHost = "imap.gmail.com";
    private const int ImapPort = 993;
    private const int DiasBusqueda = 30;
    private const int MaximoCoincidencias = 200;

    public async Task<GmailNotification?> GetLatestNotificationAsync(
        string correoConsulta,
        CancellationToken cancellationToken = default)
    {
        var user = Environment.GetEnvironmentVariable("GMAIL_USER")?.Trim();
        var appPassword = Environment.GetEnvironmentVariable("GMAIL_APP_PASSWORD")?.Trim();

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(appPassword))
        {
            throw new InvalidOperationException(
                "Faltan las variables GMAIL_USER y GMAIL_APP_PASSWORD. Usa una contraseña de aplicación de Google.");
        }

        var correo = correoConsulta.Trim();
        if (string.IsNullOrWhiteSpace(correo))
        {
            throw new InvalidOperationException("El correo a consultar es obligatorio.");
        }

        using var client = new ImapClient();
        try
        {
            await client.ConnectAsync(ImapHost, ImapPort, SecureSocketOptions.SslOnConnect, cancellationToken);
            await client.AuthenticateAsync(user, appPassword, cancellationToken);

            var query = BuildSearchQuery(correo);
            var folder = client.Inbox;
            var uids = await SearchAsync(folder, query, cancellationToken);

            // Algunas notificaciones se archivan y dejan de estar en la bandeja de entrada.
            if (uids.Count == 0)
            {
                var allMail = FindAllFolder(client);
                if (allMail is not null && !AreSameFolder(allMail, folder))
                {
                    uids = await SearchAsync(allMail, query, cancellationToken);
                    if (uids.Count > 0)
                    {
                        folder = allMail;
                    }
                }
            }

            if (uids.Count == 0)
            {
                return null;
            }

            // Los UID más altos corresponden a los correos más recientes.
            var recientes = uids.Count > MaximoCoincidencias
                ? uids.Skip(uids.Count - MaximoCoincidencias).ToList()
                : uids;

            var summaries = await folder.FetchAsync(
                recientes,
                MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate,
                cancellationToken);

            var latest = summaries
                .OrderByDescending(item => item.InternalDate ?? item.Envelope?.Date ?? DateTimeOffset.MinValue)
                .ThenByDescending(item => item.UniqueId.Id)
                .FirstOrDefault();

            if (latest is null)
            {
                return null;
            }

            var message = await folder.GetMessageAsync(latest.UniqueId, cancellationToken);
            var html = message.HtmlBody;
            var text = message.TextBody ?? StripHtml(html ?? string.Empty);

            string safeHtml;
            try
            {
                safeHtml = await SanitizeHtmlAsync(html ?? $"<p>{WebUtility.HtmlEncode(text)}</p>");
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "No se pudo sanitizar el HTML del correo; se mostrará texto plano.");
                safeHtml = $"<p>{WebUtility.HtmlEncode(text)}</p>";
            }

            return new GmailNotification(
                message.Subject ?? "Notificación de servicio",
                message.From.Mailboxes.FirstOrDefault()?.ToString() ?? "Remitente no disponible",
                latest.InternalDate ?? (message.Date == DateTimeOffset.MinValue ? null : message.Date),
                text.Trim(),
                await BuildSummaryAsync(safeHtml),
                BuildSupportReference(message, text),
                safeHtml);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (MailKit.Security.AuthenticationException)
        {
            throw new InvalidOperationException(
                "Gmail rechazó la autenticación IMAP. Verifica GMAIL_USER y que GMAIL_APP_PASSWORD sea una contraseña de aplicación válida.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "No se pudo consultar Gmail por IMAP.");
            throw new InvalidOperationException(
                $"No se pudo consultar Gmail por IMAP: {exception.Message}");
        }
        finally
        {
            if (client.IsConnected)
            {
                await client.DisconnectAsync(true, CancellationToken.None);
            }
        }
    }

    private static SearchQuery BuildSearchQuery(string correo)
        => SearchQuery.And(
            SearchQuery.DeliveredAfter(FechaPeru.Hoy.AddDays(-DiasBusqueda)),
            SearchQuery.Or(
                SearchQuery.ToContains(correo),
                SearchQuery.Or(
                    SearchQuery.HeaderContains("Delivered-To", correo),
                    SearchQuery.HeaderContains("X-Forwarded-To", correo))));

    private static async Task<IList<UniqueId>> SearchAsync(
        IMailFolder folder,
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        if (!folder.IsOpen)
        {
            await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
        }

        return await folder.SearchAsync(query, cancellationToken);
    }

    private static IMailFolder? FindAllFolder(ImapClient client)
    {
        var personalNamespace = client.PersonalNamespaces.FirstOrDefault();
        if (personalNamespace is null)
        {
            return null;
        }

        var personalFolder = client.GetFolder(personalNamespace);
        return personalFolder
            .GetSubfolders(true)
            .FirstOrDefault(folder => folder.Attributes.HasFlag(FolderAttributes.All));
    }

    private static bool AreSameFolder(IMailFolder first, IMailFolder second)
        => string.Equals(first.FullName, second.FullName, StringComparison.OrdinalIgnoreCase);

    private static string BuildSupportReference(MimeMessage message, string text)
    {
        var header = message.Headers["X-Support-Reference"];
        if (!string.IsNullOrWhiteSpace(header))
        {
            return header.Trim();
        }

        // Código de verificación: busca un número cercano a palabras clave.
        var code = Regex.Match(
            text,
            @"(?i)(?:c[oó]digo|code|verificaci[oó]n|pin|contrase[nñ]a)[^\d]{0,30}(\d{4,8})");

        if (!code.Success)
        {
            code = Regex.Match(text, @"\b(\d{6})\b");
        }

        if (code.Success)
        {
            return code.Groups[1].Value;
        }

        // Enlace de acción (por ejemplo, actualizar el hogar de Netflix).
        var link = Regex.Match(text, @"https?://[^\s""<>]+", RegexOptions.IgnoreCase);
        return link.Success
            ? link.Value.TrimEnd('.', ',', ')', ']')
            : "Sin referencia interna";
    }

    private static string StripHtml(string html)
    {
        var text = Regex.Replace(html, "<[^>]+>", " ");
        return WebUtility.HtmlDecode(Regex.Replace(text, @"\s+", " ")).Trim();
    }

    private static async Task<string> SanitizeHtmlAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(request => request.Content(html));

        foreach (var element in document.All.ToArray())
        {
            if (element.LocalName is "script" or "style" or "iframe" or "object" or "embed" or "form" or "meta" or "link" or "base")
            {
                element.Remove();
                continue;
            }

            foreach (var attribute in element.Attributes.ToArray())
            {
                var name = attribute.Name;
                var value = attribute.Value.Trim();

                if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("srcdoc", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("formaction", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("srcset", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("poster", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("background", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("xlink:href", StringComparison.OrdinalIgnoreCase))
                {
                    element.RemoveAttribute(name);
                    continue;
                }

                // Los enlaces se muestran como texto; el enlace útil se extrae aparte.
                if (name.Equals("href", StringComparison.OrdinalIgnoreCase))
                {
                    element.RemoveAttribute(name);
                    continue;
                }

                // Solo se permiten imágenes embebidas; las remotas permiten rastreo.
                if (name.Equals("src", StringComparison.OrdinalIgnoreCase)
                    && !value.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                {
                    element.RemoveAttribute(name);
                    continue;
                }

                if (value.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                    || value.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase))
                {
                    element.RemoveAttribute(name);
                }
            }
        }

        var body = document.Body?.InnerHtml ?? string.Empty;
        const string csp =
            "<meta charset=\"utf-8\">" +
            "<meta http-equiv=\"Content-Security-Policy\" " +
            "content=\"default-src 'none'; img-src data:; style-src 'unsafe-inline'; font-src data:\">";

        return csp + body;
    }

    private static async Task<string> BuildSummaryAsync(string sanitizedHtml)
    {
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(request => request.Content(sanitizedHtml));
        var text = Regex.Replace(document.Body?.TextContent ?? string.Empty, @"\s+", " ").Trim();
        return text.Length <= 800 ? text : $"{text[..800].TrimEnd()}…";
    }
}
