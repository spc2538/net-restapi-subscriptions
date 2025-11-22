using System.Net;
using System.Net.Mail;

namespace NetRestApiSubscriptions.Services
{
    public interface IEmailService
    {
        Task SendEmailAsync(string to, string subject, string body);
    }
}
