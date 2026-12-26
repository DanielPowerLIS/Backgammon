using System;

namespace Backgammon.Server.Services.Data.Accounts
{
    internal class VerificationState
    {
        public string CurrentVerificationId { get; set; }

        public DateTime LastEmailSentUtc { get; set; }

        public object Queue { get; }

        internal string ReplacementVerificationId { get; set; }

        public VerificationState()
        {
            Queue = new object();
            CurrentVerificationId = string.Empty;
            ReplacementVerificationId = string.Empty;
        }
    }
}