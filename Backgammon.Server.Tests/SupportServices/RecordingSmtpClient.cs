using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading;

using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Backgammon.Server.Tests.SupportServices
{
    internal sealed class RecordingSmtpClient : SmtpClient
    {
        public List<string> Operations { get; } = new List<string>();
        public (string Host, int Port, SecureSocketOptions Security) Connection { get; private set; }
        public string SenderAddress { get; private set; }
        public MimeMessage Message { get; private set; }
        public bool DisconnectedGracefully { get; private set; }
        public string FailingOperation { get; set; }

        public override void Connect(string host, int port, SecureSocketOptions options,
            CancellationToken cancellationToken = default)
        {
            Record("Connect");
            Connection = (host, port, options);
        }

        public override void Authenticate(Encoding encoding, ICredentials credentials,
            CancellationToken cancellationToken = default)
        {
            Record("Authenticate");
            SenderAddress = credentials.GetCredential(new Uri("smtp://" + Connection.Host), "PLAIN").UserName;
        }

        public override SendResult Send(FormatOptions options, ISendRequest request, CancellationToken cancellationToken = default)
        {
            Record("Send");
            Message = request.Message;
            return new SendResult("Message accepted", Array.Empty<MailboxAddress>(), Array.Empty<MailboxAddress>());
        }

        public override void Disconnect(bool quit, CancellationToken cancellationToken = default)
        {
            Record("Disconnect");
            DisconnectedGracefully = quit;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Record("Dispose");
            }

            base.Dispose(disposing);
        }

        private void Record(string operation)
        {
            Operations.Add(operation);
            if (operation == FailingOperation)
            {
                throw new InvalidOperationException(operation + " failed.");
            }
        }
    }
}
