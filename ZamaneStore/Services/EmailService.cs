using System.Net;
using System.Net.Mail;

namespace ZamaneStore.Services;

public class EmailService
{
    private readonly IConfiguration _config;

    public EmailService(IConfiguration config)
    {
        _config = config;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody)
    {
        var section = _config.GetSection("Email");
        var host = section["SmtpHost"]!;
        var port = int.Parse(section["SmtpPort"]!);
        var senderEmail = section["SenderEmail"]!;
        var senderName = section["SenderName"]!;
        var password = section["AppPassword"]!;

        using var client = new SmtpClient(host, port)
        {
            Credentials = new NetworkCredential(senderEmail, password),
            EnableSsl = true
        };

        var message = new MailMessage
        {
            From = new MailAddress(senderEmail, senderName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };

        message.To.Add(toEmail);
        await client.SendMailAsync(message);
    }
}