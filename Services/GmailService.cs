using System.Net;
using System.Text.RegularExpressions;
using AngleSharp;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace bot_net.Services;

public interface IGmailService
{
    Task<GmailNotification?> GetLatestNotificationAsync(string correoConsulta, CancellationToken cancellationToken = default);
}

public sealed record GmailNotification(
    string Subject,
    string Sender,
    DateTimeOffset? ReceivedAt,
    string BodyText,
    string Summary,
    string SupportReference,
    string HtmlBody);

public sealed class GmailService : IGmailService
{
    public async Task<GmailNotification?> GetLatestNotificationAsync(
        string correoConsulta,
        CancellationToken cancellationToken = default)
    {
        var user = Environment.GetEnvironmentVariable("GMAIL_USER")?.Trim();
        var appPassword = Environment.GetEnvironmentVariable("GMAIL_APP_PASSWORD")?.Trim();

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(appPassword))
        {
            throw new InvalidOperationException(
                "Faltan las variables GMAIL_USER y GMAIL_APP_PASSWORD en Railway. Usa una contraseña de aplicación de Google.");
        }

        if (string.IsNullOrWhiteSpace(correoConsulta))
        {
            throw new InvalidOperationException("El correo a consultar es obligatorio.");
        }

        using var client = new ImapClient();
        try
        {
            await client.ConnectAsync("imap.gmail.com", 993, SecureSocketOptions.SslOnConnect, cancellationToken);
            await client.AuthenticateAsync(user, appPassword, cancellationToken);

            var inbox = client.Inbox;
            await inbox.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            var correo = correoConsulta.Trim();
            var matchingUids = await inbox.SearchAsync(
                SearchQuery.Or(
                    SearchQuery.ToContains(correo),
                    SearchQuery.Or(
                        SearchQuery.FromContains(correo),
                        SearchQuery.Or(SearchQuery.CcContains(correo), SearchQuery.BodyContains(correo)))),
                cancellationToken);

            var candidates = new List<(UniqueId Uid, DateTimeOffset ReceivedAt)>();
            foreach (var uid in matchingUids)
            {
                var summary = await inbox.FetchAsync(
                    [uid],
                    MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate,
                    cancellationToken);
                var item = summary.FirstOrDefault();
                if (item is null)
                {
                    continue;
                }

                candidates.Add((uid, item.InternalDate ?? DateTimeOffset.MinValue));
            }

            foreach (var candidate in candidates
                .OrderByDescending(item => item.ReceivedAt)
                .ThenByDescending(item => item.Uid.Id))
            {
                var uid = candidate.Uid;

                var message = await inbox.GetMessageAsync(uid, cancellationToken);
                var html = message.HtmlBody;
                var text = message.TextBody ?? StripHtml(html ?? string.Empty);
                var safeHtml = await SanitizeHtmlAsync(html ?? $"<p>{WebUtility.HtmlEncode(text)}</p>");
                var headers = message.Headers;

                return new GmailNotification(
                    message.Subject ?? "Correo de Netflix",
                    message.From.Mailboxes.FirstOrDefault()?.ToString() ?? "Remitente no disponible",
                    message.Date == DateTimeOffset.MinValue ? null : message.Date,
                    text.Trim(),
                    await BuildSummaryAsync(safeHtml),
                    headers["X-Support-Reference"] ?? "Sin referencia interna",
                    html ?? $"<p>{WebUtility.HtmlEncode(text)}</p>");
            }

            return null;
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
            if (element.LocalName is "script" or "style" or "iframe" or "object" or "embed" or "form")
            {
                element.Remove();
                continue;
            }

            foreach (var attribute in element.Attributes.ToArray())
            {
                if (attribute.Name.StartsWith("on", StringComparison.OrdinalIgnoreCase)
                    || attribute.Name.Equals("srcdoc", StringComparison.OrdinalIgnoreCase)
                    || (attribute.Name is "href" or "src" &&
                        (attribute.Value.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                         || attribute.Value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))))
                {
                    element.RemoveAttribute(attribute.Name);
                }
            }
        }

        return document.Body?.InnerHtml ?? string.Empty;
    }

    private static async Task<string> BuildSummaryAsync(string sanitizedHtml)
    {
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(request => request.Content(sanitizedHtml));
        var text = Regex.Replace(document.Body?.TextContent ?? string.Empty, @"\s+", " ").Trim();
        return text.Length <= 800 ? text : $"{text[..800].TrimEnd()}…";
    }
}
