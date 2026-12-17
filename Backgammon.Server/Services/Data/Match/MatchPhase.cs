using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Match
{
    [DataContract]
    public enum MatchPhase
    {
        [EnumMember]
        WaitingForPlayers,

        [EnumMember]
        StartingCountdown,

        [EnumMember]
        OpeningRoll,

        [EnumMember]
        WaitingForRoll,

        [EnumMember]
        MovingCheckers,

        [EnumMember]
        Finished
    }
}