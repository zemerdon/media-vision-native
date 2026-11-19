using MailKit.Net.Smtp;
using MailKit.Security;
using MediaVision.Common.Http.Dispatchers;
using MediaVision.Core.Notifications.Email;
using MimeKit;
using NLog;

namespace MediaVision.Core.Movies.Notifications.Email
{
    public interface IMovieSmtpTransport
    {
        void Send(MimeMessage message, MovieEmailSettings settings);
    }

    // Movie email has a dedicated sender and settings contract. No Series
    // notification/SMTP definition, status, or operational defaults are read.
    public class MovieSmtpTransport : IMovieSmtpTransport
    {
        private readonly ICertificateValidationService _certificateValidationService;
        private readonly Logger _logger;

        public MovieSmtpTransport(ICertificateValidationService certificateValidationService, Logger logger)
        {
            _certificateValidationService = certificateValidationService;
            _logger = logger;
        }

        public void Send(MimeMessage message, MovieEmailSettings settings)
        {
            using var client = new SmtpClient
            {
                Timeout = 10000,
                ServerCertificateValidationCallback = _certificateValidationService.ShouldByPassValidationError
            };

            var encryption = (EmailEncryptionType)settings.UseEncryption;
            var options = encryption switch
            {
                EmailEncryptionType.Always => settings.Port == 465
                    ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls,
                EmailEncryptionType.Never => SecureSocketOptions.None,
                _ => SecureSocketOptions.Auto
            };

            _logger.Debug("Connecting to configured Movie email server");
            client.Connect(settings.Server, settings.Port, options);

            if (!string.IsNullOrWhiteSpace(settings.Username))
            {
                client.Authenticate(settings.Username, settings.Password);
            }

            client.Send(message);
            client.Disconnect(true);
        }
    }
}
