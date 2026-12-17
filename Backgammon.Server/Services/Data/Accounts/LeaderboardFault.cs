using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Accounts
{
    [DataContract]
    public class LeaderboardFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}
