using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class VerificationFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}