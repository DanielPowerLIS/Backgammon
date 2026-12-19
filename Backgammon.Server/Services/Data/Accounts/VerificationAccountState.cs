using System;

namespace Backgammon.Server.Services.Data.Accounts
{
    internal class VerificationAccountState
    {
        public string CurrentRequestId { get; set; }

        public DateTime LastEmailSentUtc { get; set; }

        internal object Gate { get; }

        internal string ReplacementRequestId { get; set; }

        public VerificationAccountState()
        {
            Gate = new object();
            CurrentRequestId = string.Empty;
            ReplacementRequestId = string.Empty;
        }
    }
}