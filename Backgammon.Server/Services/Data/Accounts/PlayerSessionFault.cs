using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    internal class PlayerSessionFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}
