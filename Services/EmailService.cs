using System.Net;
using System.Net.Http.Json;
using System.Text;
using AthenaEcommerce_website.Models;

namespace AthenaEcommerce_website.Services;

public class EmailService
{
    private readonly HttpClient _http;          // makes the web request
    private readonly IConfiguration _config;    // reads Email:* settings
    private readonly IWebHostEnvironment _env;  // Development or Production
    private readonly ILogger<EmailService> _log;// server log

    public EmailService(HttpClient http, IConfiguration config, IWebHostEnvironment env, ILogger<EmailService> log)
    {
        _http = http; _config = config; _env = env; _log = log;
        _http.Timeout = TimeSpan.FromSeconds(10);
    }

    public async Task<bool> SendAsync(string to, string subject, string html)
    {
        var key = _config["Email:ApiKey"];
        var from = _config["Email:FromAddress"];
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(from))
        {
            if (_env.IsDevelopment()) _log.LogWarning("Email not configured. To {To}: {Html}", to, html);
            else _log.LogError("Email settings are missing");
            return false;
        }
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
            request.Headers.Add("api-key", key);
            request.Content = JsonContent.Create(new
            {
                sender = new { name = "Athena", email = from },
                to = new[] { new { email = to } },
                subject,
                htmlContent = html
            });
            using var response = await _http.SendAsync(request);
            if (response.IsSuccessStatusCode) return true;
            _log.LogError("Brevo refused the email: {Status}", response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Could not reach Brevo");
            return false;
        }
    }

    public Task<bool> SendConfirmationAsync(string to, string firstName, string link) =>
        SendAsync(to, "Confirm your Athena admin email",
            $"<p>Hi {WebUtility.HtmlEncode(firstName)},</p><p><a href=\"{WebUtility.HtmlEncode(link)}\">Confirm my email</a></p><p>This link expires in 24 hours.</p>");

    public Task<bool> SendReceiptAsync(Order order)
    {
        var rows = new StringBuilder();
        foreach (var l in order.OrderItems)
            rows.Append($"<tr><td>{WebUtility.HtmlEncode(l.Item?.Name ?? "Item")} (size {l.Size})</td><td>{l.Quantity}</td><td>KSh {l.PriceAtPurchase * l.Quantity:N2}</td></tr>");
        var html = $"<h2>Thank you, {WebUtility.HtmlEncode(order.FirstName)}</h2><p>Order <b>{order.OrderReference}</b><br>M-Pesa: <b>{WebUtility.HtmlEncode(order.MpesaReceiptNumber ?? "-")}</b></p><table cellpadding=\"8\" border=\"1\">{rows}</table><p><b>Total: KSh {order.TotalPrice:N2}</b></p>";
        return SendAsync(order.Email, $"Your Athena receipt {order.OrderReference}", html);
    }
}