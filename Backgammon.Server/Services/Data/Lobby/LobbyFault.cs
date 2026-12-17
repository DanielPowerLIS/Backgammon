using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Lobby
{
    [DataContract]
    public class LobbyFault
    {
        [DataMember]
        public string ErrorCode { get; set; }
    }
}
