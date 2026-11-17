using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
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
    Task<GmailNotification?> GetLatestNotificationAsync(string clientEmail, string? filter = null, CancellationToken cancellationToken = default);
}

public sealed record GmailNotification(
    string Subject,
    string Sender,
    DateTimeOffset? ReceivedAt,
    string BodyText,
    string Summary,
    string SupportReference,
    string SafeHtml);

public sealed class GmailService(IOptions<GmailOptions> options, IWebHostEnvironment environment) : IGmailService
{
    private static readonly string[] Scopes = [GoogleGmailService.Scope.GmailReadonly];
    private readonly GmailOptions settings = options.Value;

    public async Task<GmailNotification?> GetLatestNotificationAsync(
        string clientEmail,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        var targetEmail = (Environment.GetEnvironmentVariable("GMAIL_MAILBOX") ?? settings.TargetEmail).Trim();

        if (string.IsNullOrWhiteSpace(targetEmail))
        {
            throw new InvalidOperationException("No se configuró Gmail:TargetEmail.");
        }

        var credential = await CreateCredentialAsync(cancellationToken);

        var gmail = new GoogleGmailService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = settings.ApplicationName
        });

        var query = BuildQuery(clientEmail, filter);
        var listRequest = gmail.Users.Messages.List(targetEmail);
        listRequest.Q = query;
        listRequest.MaxResults = 20;
        var messages = await listRequest.ExecuteAsync(cancellationToken);
        if (messages.Messages is null || messages.Messages.Count == 0)
        {
            return null;
        }

        var candidates = new List<Message>();
        foreach (var messageReference in messages.Messages)
        {
            var getRequest = gmail.Users.Messages.Get(targetEmail, messageReference.Id);
            getRequest.Format = Google.Apis.Gmail.v1.UsersResource.MessagesResource.GetRequest.FormatEnum.Full;
            candidates.Add(await getRequest.ExecuteAsync(cancellationToken));
        }

        var message = candidates.OrderByDescending(item => item.InternalDate ?? 0).First();
        var html = ExtractHtmlBody(message.Payload) ?? ExtractPlainTextPart(message.Payload);
        var bodyText = ExtractPlainText(message.Payload) ?? StripHtml(html ?? string.Empty);

        var headers = message.Payload?.Headers ?? [];
        var subject = headers.FirstOrDefault(header => string.Equals(header.Name, "Subject", StringComparison.OrdinalIgnoreCase))?.Value
            ?? "Notificación de servicio";
        var sender = headers.FirstOrDefault(header => string.Equals(header.Name, "From", StringComparison.OrdinalIgnoreCase))?.Value
            ?? "Remitente no disponible";
        var sanitizedHtml = await SanitizeHtmlAsync(html);
        return new GmailNotification(subject, sender, message.InternalDate.HasValue
            ? DateTimeOffset.FromUnixTimeMilliseconds(message.InternalDate.Value)
            : null,
            bodyText,
            await BuildSummaryAsync(sanitizedHtml),
            ExtractSupportReference(headers),
            sanitizedHtml);
    }

    private async Task<UserCredential> CreateCredentialAsync(CancellationToken cancellationToken)
    {
        var credentialsJson = Environment.GetEnvironmentVariable("GMAIL_CREDENTIALS_JSON");
        var refreshToken = Environment.GetEnvironmentVariable("GMAIL_REFRESH_TOKEN");
        if (!string.IsNullOrWhiteSpace(credentialsJson) && !string.IsNullOrWhiteSpace(refreshToken))
        {
            using var credentialsStream = new MemoryStream(Encoding.UTF8.GetBytes(credentialsJson));
            var secrets = GoogleClientSecrets.FromStream(credentialsStream).Secrets;
            var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = secrets,
                Scopes = Scopes,
                DataStore = null
            });
            return new UserCredential(flow, "railway", new TokenResponse { RefreshToken = refreshToken });
        }

        var credentialsPath = ResolvePath(settings.CredentialsPath);
        var tokenPath = ResolvePath(settings.TokenPath);
        if (!File.Exists(credentialsPath))
        {
            throw new InvalidOperationException("Configura GMAIL_CREDENTIALS_JSON y GMAIL_REFRESH_TOKEN en Railway, o proporciona el archivo de credenciales local.");
        }

        Directory.CreateDirectory(tokenPath);
        await using var stream = new FileStream(credentialsPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await GoogleWebAuthorizationBroker.AuthorizeAsync(
            GoogleClientSecrets.FromStream(stream).Secrets,
            Scopes,
            "support-mailbox",
            cancellationToken,
            new FileDataStore(tokenPath));
    }

    private string ResolvePath(string path) => Path.IsPathRooted(path)
        ? path
        : Path.Combine(environment.ContentRootPath, path);

    private string BuildQuery(string clientEmail, string? filter)
    {
        var escapedEmail = EscapeQueryValue(clientEmail.Trim());
        var query = string.IsNullOrWhiteSpace(settings.SearchQuery)
            ? $"in:inbox newer_than:{Math.Clamp(settings.LookbackDays, 1, 365)}d (to:\"{escapedEmail}\" from:\"{escapedEmail}\")"
            : settings.SearchQuery.Replace("{clientEmail}", escapedEmail, StringComparison.OrdinalIgnoreCase);

        if (settings.UnreadOnly && !query.Contains("is:unread", StringComparison.OrdinalIgnoreCase))
        {
            query += " is:unread";
        }

        var optionalFilter = string.IsNullOrWhiteSpace(filter) ? settings.SubjectFilter : filter;
        if (!string.IsNullOrWhiteSpace(optionalFilter))
        {
            var escapedFilter = EscapeQueryValue(optionalFilter.Trim());
            query += optionalFilter.Contains('@', StringComparison.Ordinal)
                ? $" (from:\"{escapedFilter}\" to:\"{escapedFilter}\")"
                : $" subject:\"{escapedFilter}\"";
        }

        return query;
    }

    private static string? ExtractPlainText(MessagePart? part)
    {
        if (part is null) return null;
        if (string.Equals(part.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase))
        {
            return FromBase64ForUrlString(part.Body?.Data);
        }
        foreach (var child in part.Parts ?? [])
        {
            var text = ExtractPlainText(child);
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }
        return null;
    }

    private static string StripHtml(string html)
    {
        var text = Regex.Replace(html, "<[^>]+>", " ");
        return WebUtility.HtmlDecode(Regex.Replace(text, @"\s+", " ")).Trim();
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
