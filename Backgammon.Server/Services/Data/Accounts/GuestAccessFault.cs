using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class GuestAccessFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}