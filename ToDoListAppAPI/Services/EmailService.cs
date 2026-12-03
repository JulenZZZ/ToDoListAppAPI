using System.Net;
using System.Net.Http.Json;

namespace ToDoListAppAPI.Services
{
    public class EmailOptions
    {
        /// <summary>Resend API key. Without it (and From) the API sends no email and says so.</summary>
        public string? ResendApiKey { get; set; }

        /// <summary>Sender, e.g. "ToDoListApp &lt;no-reply@example.com&gt;", on a domain verified in Resend.</summary>
        public string? From { get; set; }

        /// <summary>Where the links in the emails point.</summary>
        public string AppUrl { get; set; } = "https://to-do-list-app-angular-frontend.vercel.app";

        public bool Enabled => !string.IsNullOrWhiteSpace(ResendApiKey) && !string.IsNullOrWhiteSpace(From);
    }

    public interface IEmailService
    {
        bool Enabled { get; }
        System.Threading.Tasks.Task SendVerificationAsync(string to, string name, string userId, string token, string? language);
        System.Threading.Tasks.Task SendPasswordResetAsync(string to, string name, string userId, string token, string? language);
    }

    public class ResendEmailService : IEmailService
    {
        private readonly HttpClient _http;
        private readonly EmailOptions _options;
        private readonly ILogger<ResendEmailService> _logger;

        public ResendEmailService(HttpClient http, Microsoft.Extensions.Options.IOptions<EmailOptions> options, ILogger<ResendEmailService> logger)
        {
            _http = http;
            _options = options.Value;
            _logger = logger;
        }

        public bool Enabled => _options.Enabled;

        public System.Threading.Tasks.Task SendVerificationAsync(string to, string name, string userId, string token, string? language)
        {
            var t = EmailTexts.For(language);
            var link = Link("verify-email", userId, token);
            return SendAsync(to, t.VerifySubject, Html(t.Hello(name), t.VerifyBody, t.VerifyButton, link, t.Ignore));
        }

        public System.Threading.Tasks.Task SendPasswordResetAsync(string to, string name, string userId, string token, string? language)
        {
            var t = EmailTexts.For(language);
            var link = Link("reset-password", userId, token);
            return SendAsync(to, t.ResetSubject, Html(t.Hello(name), t.ResetBody, t.ResetButton, link, t.Ignore));
        }

        private string Link(string page, string userId, string token) =>
            $"{_options.AppUrl.TrimEnd('/')}/{page}?user={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";

        private async System.Threading.Tasks.Task SendAsync(string to, string subject, string html)
        {
            if (!Enabled)
            {
                return;
            }
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
            {
                Content = JsonContent.Create(new { from = _options.From, to = new[] { to }, subject, html })
            };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ResendApiKey);
            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                // Never log the address or the link: only that it failed
                _logger.LogWarning("Resend refused an email with status {Status}", (int)response.StatusCode);
                throw new InvalidOperationException("The email could not be sent.");
            }
        }

        private static string Html(string hello, string body, string button, string link, string ignore)
        {
            Func<string?, string?> e = WebUtility.HtmlEncode;
            return $"""
                <div style="font-family:Roboto,Arial,sans-serif;max-width:480px;margin:auto;color:#1a1c1e">
                  <h2 style="color:#005cbb">ToDoListApp</h2>
                  <p>{e(hello)}</p>
                  <p>{e(body)}</p>
                  <p style="margin:28px 0">
                    <a href="{e(link)}" style="background:#005cbb;color:#fff;padding:12px 20px;border-radius:20px;text-decoration:none">{e(button)}</a>
                  </p>
                  <p style="color:#5f6368;font-size:13px">{e(ignore)}</p>
                </div>
                """;
        }
    }

    internal record EmailTexts(
        Func<string, string> Hello,
        string VerifySubject, string VerifyBody, string VerifyButton,
        string ResetSubject, string ResetBody, string ResetButton,
        string Ignore)
    {
        public static EmailTexts For(string? language) => language switch
        {
            "es" => new(
                name => $"Hola, {name}:",
                "Confirma tu email", "Confirma tu dirección de email para proteger tu cuenta de ToDoListApp.", "Confirmar email",
                "Restablece tu contraseña", "Hemos recibido una solicitud para cambiar tu contraseña. El enlace caduca en unas horas.", "Elegir una contraseña nueva",
                "Si no has sido tú, ignora este email."),
            "pl" => new(
                name => $"Cześć, {name}!",
                "Potwierdź swój email", "Potwierdź adres email, aby chronić swoje konto ToDoListApp.", "Potwierdź email",
                "Zresetuj hasło", "Otrzymaliśmy prośbę o zmianę hasła. Link wygaśnie za kilka godzin.", "Ustaw nowe hasło",
                "Jeśli to nie ty, zignoruj tę wiadomość."),
            _ => new(
                name => $"Hi {name},",
                "Confirm your email", "Confirm your email address to protect your ToDoListApp account.", "Confirm email",
                "Reset your password", "We received a request to change your password. The link expires in a few hours.", "Choose a new password",
                "If this wasn't you, ignore this email.")
        };
    }
}
