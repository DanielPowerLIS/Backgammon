using System;

namespace Backgammon.Server.Services.Data.Accounts
{
    internal class VerificationAccountState
    {
        internal object Gate { get; } = new object();

        public string CurrentRequestId { get; set; }

        public DateTime LastEmailSentUtc { get; set; }
    }
}
