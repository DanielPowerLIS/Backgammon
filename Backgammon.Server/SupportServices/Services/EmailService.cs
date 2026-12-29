using System;
using System.Configuration;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Text;

namespace Backgammon.Server.SupportServices.Services
{
    internal class EmailService
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _address;
        private readonly string _password;
        private readonly string _senderName;
        private readonly Func<SmtpClient> _createClient;

        public EmailService()
            : this(key => ConfigurationManager.AppSettings[key], () => new SmtpClient())
        {
        }

        internal EmailService(Func<string, string> readSetting, Func<SmtpClient> createClient)
        {
            _host = GetSetting(readSetting, "EmailHost");
            _port = GetPort(readSetting);
            _address = GetSetting(readSetting, "EmailAddress");
            _password = GetSetting(readSetting, "EmailPassword");
            _senderName = GetSetting(readSetting, "EmailSenderName");
            _createClient = createClient;
        }

        public void Send(string recipient, string subject, string body)
        {
            MimeMessage message = CreateMessage(recipient, subject, body);

            using (SmtpClient client = _createClient())
            {
                client.Connect(_host, _port, SecureSocketOptions.StartTls);
                client.Authenticate(_address, _password);
                client.Send(message);
                client.Disconnect(true);
            }
        }

        internal static void SendMessage(string recipient, string subject, string body)
        {
            var service = new EmailService();
            service.Send(recipient, subject, body);
        }

        private MimeMessage CreateMessage(string recipient, string subject, string body)
        {
            var message = new MimeMessage();
            var sender = new MailboxAddress(_senderName, _address);
            MailboxAddress receiver = MailboxAddress.Parse(recipient);

            message.From.Add(sender);
            message.To.Add(receiver);
            message.Subject = subject;
            message.Body = new TextPart(TextFormat.Plain)
            {
                Text = body
            };

            return message;
        }

        private static string GetSetting(Func<string, string> readSetting, string key)
        {
            string value = readSetting(key);

            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ConfigurationErrorsException("A required email setting is missing: " + key);
            }

            return value;
        }

        private static int GetPort(Func<string, string> readSetting)
        {
            string portValue = GetSetting(readSetting, "EmailPort");
            bool validPort = int.TryParse(portValue, out int port);

            if (!validPort || port <= 0 || port > ushort.MaxValue)
            {
                throw new ConfigurationErrorsException("The email port configuration is invalid.");
            }

            return port;
        }
    }
}
