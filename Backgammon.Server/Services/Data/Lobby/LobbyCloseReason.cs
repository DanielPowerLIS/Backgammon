using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Lobby
{
    [DataContract]
    public enum LobbyCloseReason
    {
        [EnumMember]
        Unspecified = 0,

        [EnumMember]
        HostLeft = 1,

        [EnumMember]
        PlayerKicked = 2,

        [EnumMember]
        PreparationTimedOut = 3
    }
}
