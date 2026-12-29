using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;

using MailKit.Security;
using MimeKit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.SupportServices.Services;

namespace Backgammon.Server.Tests.SupportServices
{
    [TestClass]
    public sealed class EmailServiceTests
    {
        private const string Recipient = "player@example.test";
        private const string Sender = "server@example.test";
        private const string Subject = "Backgammon verification";
        private const string MessageBody = "Use code AB1234 to confirm your registration.";

        private readonly RecordingSmtpClient _smtp = new RecordingSmtpClient();
        private readonly Dictionary<string, string> _settings = new Dictionary<string, string>
        {
            { "EmailHost", "mail.example.test" },
            { "EmailPort", "587" },
            { "EmailAddress", Sender },
            { "EmailPassword", "test-credential" },
            { "EmailSenderName", "Backgammon" }
        };

        [TestMethod]
        [TestCategory("Normal")]
        public void Send_ValidSettings_ConnectsWithStartTlsAndSendsPlainText()
        {
            var service = new EmailService(ReadSetting, CreateClient);

            service.Send(Recipient, Subject, MessageBody);

            MailboxAddress sender = _smtp.Message.From.Mailboxes.Single();
            MailboxAddress receiver = _smtp.Message.To.Mailboxes.Single();
            Assert.AreEqual((("mail.example.test", 587, SecureSocketOptions.StartTls), Sender, "Backgammon", Sender,
                Recipient, Subject, MessageBody),
                (_smtp.Connection, _smtp.SenderAddress, sender.Name, sender.Address, receiver.Address,
                    _smtp.Message.Subject, _smtp.Message.TextBody));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Send_TransportAcceptsMessage_ClosesGracefullyAndDisposesClient()
        {
            var service = new EmailService(ReadSetting, CreateClient);

            service.Send(Recipient, Subject, MessageBody);

            Assert.AreEqual(("Connect,Authenticate,Send,Disconnect,Dispose", true),
                (string.Join(",", _smtp.Operations), _smtp.DisconnectedGracefully));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow("1", 1)]
        [DataRow("65535", 65535)]
        public void Send_ValidPortBoundary_UsesConfiguredPort(string value, int expected)
        {
            _settings["EmailPort"] = value;
            var service = new EmailService(ReadSetting, CreateClient);

            service.Send(Recipient, Subject, MessageBody);

            Assert.AreEqual(expected, _smtp.Connection.Port);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow("EmailHost", null)]
        [DataRow("EmailPort", " ")]
        [DataRow("EmailAddress", "")]
        [DataRow("EmailPassword", null)]
        [DataRow("EmailSenderName", "\t")]
        public void Constructor_RequiredSettingMissing_ReportsSettingName(string key, string value)
        {
            _settings[key] = value;
            string message = null;

            try
            {
                new EmailService(ReadSetting, CreateClient);
            }
            catch (ConfigurationErrorsException error)
            {
                message = error.Message;
            }

            Assert.AreEqual("A required email setting is missing: " + key, message);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow("invalid")]
        [DataRow("-1")]
        [DataRow("0")]
        [DataRow("65536")]
        public void Constructor_InvalidPort_RejectsSettings(string port)
        {
            _settings["EmailPort"] = port;

            Assert.ThrowsExactly<ConfigurationErrorsException>(() => new EmailService(ReadSetting, CreateClient));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Send_MalformedRecipient_DoesNotOpenSmtpConnection()
        {
            var service = new EmailService(ReadSetting, CreateClient);
            Type errorType = null;

            try
            {
                service.Send("@", Subject, MessageBody);
            }
            catch (ParseException error)
            {
                errorType = error.GetType();
            }

            Assert.AreEqual((typeof(ParseException), 0), (errorType, _smtp.Operations.Count));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow("Connect", "Connect,Dispose")]
        [DataRow("Authenticate", "Connect,Authenticate,Dispose")]
        [DataRow("Send", "Connect,Authenticate,Send,Dispose")]
        [DataRow("Disconnect", "Connect,Authenticate,Send,Disconnect,Dispose")]
        public void Send_TransportOperationFails_DisposesClientAndPropagatesFailure(string operation, string expected)
        {
            _smtp.FailingOperation = operation;
            var service = new EmailService(ReadSetting, CreateClient);
            string errorMessage = null;

            try
            {
                service.Send(Recipient, Subject, MessageBody);
            }
            catch (InvalidOperationException error)
            {
                errorMessage = error.Message;
            }

            Assert.AreEqual((operation + " failed.", expected), (errorMessage, string.Join(",", _smtp.Operations)));
        }

        private string ReadSetting(string key) => _settings[key];

        private RecordingSmtpClient CreateClient() => _smtp;
    }
}
