using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Options;
using GoogleGmailService = Google.Apis.Gmail.v1.GmailService;

namespace bot_net.Services;

public sealed class GmailOptions
{
    public const string SectionName = "Gmail";
    public string CredentialsPath { get; set; } = "secrets/credentials.json";
    public string TokenPath { get; set; } = "secrets/token.json";
    public string ApplicationName { get; set; } = "BotNet Support Notifications";
    public string TargetEmail { get; set; } = string.Empty;
    public string SearchQuery { get; set; } = string.Empty;
    public string SubjectFilter { get; set; } = string.Empty;
    public bool UnreadOnly { get; set; }
    public int LookbackDays { get; set; } = 30;
}

public interface IGmailService
{
    Task<GmailNotification?> GetLatestNotificationAsync(string clientEmail, CancellationToken cancellationToken = default);
}

public sealed record GmailNotification(
    string Subject,
    DateTimeOffset? ReceivedAt,
    string Summary,
    string SupportReference,
    string SafeHtml);

public sealed class GmailService(IOptions<GmailOptions> options, IWebHostEnvironment environment) : IGmailService
{
    private static readonly string[] Scopes = [GoogleGmailService.Scope.GmailReadonly];
    private readonly GmailOptions settings = options.Value;

    public async Task<GmailNotification?> GetLatestNotificationAsync(
        string clientEmail,
        CancellationToken cancellationToken = default)
    {
        var credentialsPath = ResolvePath(settings.CredentialsPath);
        var tokenPath = ResolvePath(settings.TokenPath);
        var targetEmail = settings.TargetEmail.Trim();

        if (!File.Exists(credentialsPath))
        {
            throw new InvalidOperationException($"No se encontró el archivo de credenciales de Gmail: {credentialsPath}");
        }

        if (string.IsNullOrWhiteSpace(targetEmail))
        {
            throw new InvalidOperationException("No se configuró Gmail:TargetEmail.");
        }

        Directory.CreateDirectory(tokenPath);

        using var stream = new FileStream(credentialsPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
            GoogleClientSecrets.FromStream(stream).Secrets,
            Scopes,
            "support-mailbox",
            cancellationToken,
            new FileDataStore(tokenPath));

        var gmail = new GoogleGmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = settings.ApplicationName
        });

        var query = BuildQuery(clientEmail);
        var listRequest = gmail.Users.Messages.List(targetEmail);
        listRequest.Q = query;
        listRequest.MaxResults = 1;
        var messages = await listRequest.ExecuteAsync(cancellationToken);
        var messageId = messages.Messages?.FirstOrDefault()?.Id;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return null;
        }

        var getRequest = gmail.Users.Messages.Get(targetEmail, messageId);
        getRequest.Format = Google.Apis.Gmail.v1.UsersResource.MessagesResource.GetRequest.FormatEnum.Full;
        var message = await getRequest.ExecuteAsync(cancellationToken);
        var html = ExtractHtmlBody(message.Payload) ?? ExtractPlainTextPart(message.Payload);
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var headers = message.Payload?.Headers ?? [];
        var subject = headers.FirstOrDefault(header => string.Equals(header.Name, "Subject", StringComparison.OrdinalIgnoreCase))?.Value
            ?? "Notificación de servicio";
        var sanitizedHtml = await SanitizeHtmlAsync(html);
        return new GmailNotification(subject, message.InternalDate.HasValue
            ? DateTimeOffset.FromUnixTimeMilliseconds(message.InternalDate.Value)
            : null,
            await BuildSummaryAsync(sanitizedHtml),
            ExtractSupportReference(headers),
            sanitizedHtml);
    }

    private string ResolvePath(string path) => Path.IsPathRooted(path)
        ? path
        : Path.Combine(environment.ContentRootPath, path);

    private string BuildQuery(string clientEmail)
    {
        var escapedEmail = EscapeQueryValue(clientEmail.Trim());
        var query = string.IsNullOrWhiteSpace(settings.SearchQuery)
            ? $"in:anywhere newer_than:{Math.Clamp(settings.LookbackDays, 1, 365)}d \"{escapedEmail}\" (hogar OR código OR codigo OR actualizar)"
            : settings.SearchQuery.Replace("{clientEmail}", escapedEmail, StringComparison.OrdinalIgnoreCase);

        if (settings.UnreadOnly && !query.Contains("is:unread", StringComparison.OrdinalIgnoreCase))
        {
            query += " is:unread";
        }

        if (!string.IsNullOrWhiteSpace(settings.SubjectFilter)
            && !query.Contains("subject:", StringComparison.OrdinalIgnoreCase))
        {
            query += $" subject:\"{EscapeQueryValue(settings.SubjectFilter.Trim())}\"";
        }

        return query;
    }

    private static string EscapeQueryValue(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private static string? ExtractHtmlBody(MessagePart? part)
    {
        if (part is null)
        {
            return null;
        }

        if (string.Equals(part.MimeType, "text/html", StringComparison.OrdinalIgnoreCase))
        {
            return FromBase64ForUrlString(part.Body?.Data);
        }

        foreach (var child in part.Parts ?? [])
        {
            var html = ExtractHtmlBody(child);
            if (!string.IsNullOrWhiteSpace(html))
            {
                return html;
            }
        }

        return null;
    }

    private static string? ExtractPlainTextPart(MessagePart? part)
    {
        if (part is null)
        {
            return null;
        }

        if (string.Equals(part.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase))
        {
            var plainText = FromBase64ForUrlString(part.Body?.Data);
            return plainText is null ? null : $"<p>{WebUtility.HtmlEncode(plainText)}</p>";
        }

        foreach (var child in part.Parts ?? [])
        {
            var plainText = ExtractPlainTextPart(child);
            if (!string.IsNullOrWhiteSpace(plainText))
            {
                return plainText;
            }
        }

        return null;
    }

    private static string? FromBase64ForUrlString(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        var normalized = data.Replace('-', '+').Replace('_', '/');
        normalized = normalized.PadRight(normalized.Length + (4 - normalized.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(normalized));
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
                    || attribute.Name.Equals("srcdoc", StringComparison.OrdinalIgnoreCase))
                {
                    element.RemoveAttribute(attribute.Name);
                    continue;
                }

                if (attribute.Name is "href" or "src"
                    && (attribute.Value.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)
                        || attribute.Value.StartsWith("data:", StringComparison.OrdinalIgnoreCase)))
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

        foreach (var element in document.All.ToArray())
        {
            var className = element.GetAttribute("class") ?? string.Empty;
            if (element.LocalName is "header" or "footer" or "nav"
                || className.Contains("legal", StringComparison.OrdinalIgnoreCase)
                || className.Contains("unsubscribe", StringComparison.OrdinalIgnoreCase))
            {
                element.Remove();
            }
        }

        var text = Regex.Replace(document.Body?.TextContent ?? string.Empty, @"\s+", " ").Trim();
        return text.Length <= 800 ? text : $"{text[..800].TrimEnd()}…";
    }

    private static string ExtractSupportReference(IEnumerable<MessagePartHeader> headers)
    {
        var reference = headers.FirstOrDefault(header =>
            string.Equals(header.Name, "X-Support-Reference", StringComparison.OrdinalIgnoreCase))?.Value;
        return string.IsNullOrWhiteSpace(reference) ? "Sin referencia interna" : reference.Trim();
    }
}
