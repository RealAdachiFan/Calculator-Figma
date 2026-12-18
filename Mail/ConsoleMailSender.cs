using Microsoft.Extensions.Logging;

namespace Calculator2.Web.Mail;

/// <summary>
/// Режим разработки: письмо «отправляется» в лог приложения.
/// Код при этом дополнительно возвращается в JSON-ответе (devCode).
/// </summary>
public class ConsoleMailSender(ILogger<ConsoleMailSender> logger) : IMailSender
{
    public Task SendRecoveryCodeAsync(string to, string code, CancellationToken ct)
    {
        logger.LogInformation(
            "DEMO-письмо (SMTP не настроен): на {Email} отправлен код восстановления {Code}",
            to, code);
        return Task.CompletedTask;
    }
}
