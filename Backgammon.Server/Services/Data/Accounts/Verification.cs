using System;
using System.Runtime.Serialization;

using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class Verification
    {
        [DataMember]
        public string VerificationId { get; set; }

        internal DateTime ExpiresAtUtc { get; set; }

        public Entrance Queue { get; }

        internal VerificationPurpose Purpose { get; set; }

        internal byte[] CodeHash { get; set; }

        internal int RemainingAttempts { get; set; }

        internal int AccountId { get; set; }

        internal string SessionId { get; set; }

        internal string ExpectedPasswordHash { get; set; }

        internal string NewPasswordHash { get; set; }

        internal RegistrationContext RegistrationContext { get; set; }

        public Verification()
        {
            Queue = new Entrance();
            Purpose = VerificationPurpose.SignIn;
            SessionId = string.Empty;
            ExpectedPasswordHash = string.Empty;
            NewPasswordHash = string.Empty;
        }
    }
}