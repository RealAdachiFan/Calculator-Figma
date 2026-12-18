namespace Calculator2.Web.Mail;

public interface IMailSender
{
    Task SendRecoveryCodeAsync(string to, string code, CancellationToken ct);
}

public sealed class MailOptions
{
    public bool SmtpEnabled { get; set; }
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public string SmtpUserName { get; set; } = "";
    public string SmtpPassword { get; set; } = "";
    public string From { get; set; } = "noreply@calculator2.local";
}
