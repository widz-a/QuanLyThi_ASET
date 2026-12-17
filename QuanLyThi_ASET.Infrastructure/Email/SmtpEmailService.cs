using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QuanLyThi_ASET.Application.Abstractions;

namespace QuanLyThi_ASET.Infrastructure.Email;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public bool Enabled { get; set; }
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string FromAddress { get; set; } = "noreply@aset.edu.vn";
    public string FromDisplayName { get; set; } = "Hệ thống Quản lý Thi & Điểm - ASET";
    public string? UserName { get; set; }
    public string? Password { get; set; }
}

/// <summary>
/// Configurable SMTP email adapter behind IEmailService (05_TECHNICAL_ARCHITECTURE.md Section 8).
/// Never hardcodes credentials; in Development when Enabled=false, safely logs delivery simulation metadata.
/// </summary>
public sealed class SmtpEmailService(
    IOptions<SmtpOptions> options,
    ILogger<SmtpEmailService> logger) : IEmailService
{
    private readonly SmtpOptions _options = options.Value;

    public bool IsConfigured => _options.Enabled && !string.IsNullOrWhiteSpace(_options.Host);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            logger.LogInformation(
                "SMTP delivery disabled or unconfigured. Skipping live SMTP send for subject '{Subject}'.",
                message.Subject);
            return;
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromDisplayName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true
        };
        mail.To.Add(message.ToAddress);

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.UserName))
        {
            client.Credentials = new NetworkCredential(_options.UserName, _options.Password);
        }

        cancellationToken.ThrowIfCancellationRequested();
        await client.SendMailAsync(mail, cancellationToken);
    }
}
