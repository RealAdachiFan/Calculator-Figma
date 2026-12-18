using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Calculator2.Web.Mail;

/// <summary>Реальная отправка через SMTP (настраивается в appsettings.json, секция Mail).</summary>
public class SmtpMailSender(IOptions<MailOptions> options) : IMailSender
{
    private readonly MailOptions _options = options.Value;

    public async Task SendRecoveryCodeAsync(string to, string code, CancellationToken ct)
    {
        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort);
        client.EnableSsl = true;
        if (!string.IsNullOrEmpty(_options.SmtpUserName))
        {
            client.Credentials = new NetworkCredential(_options.SmtpUserName, _options.SmtpPassword);
        }

        var message = new MailMessage(_options.From, to)
        {
            Subject = "Код восстановления пароля",
            Body =
                $"Здравствуйте!\n\n" +
                $"Код восстановления пароля: {code}\n" +
                $"Код действителен 10 минут.\n\n" +
                $"Если вы не запрашивали восстановление — проигнорируйте это письмо.",
            IsBodyHtml = false,
        };

        await client.SendMailAsync(message, ct);
    }
}
