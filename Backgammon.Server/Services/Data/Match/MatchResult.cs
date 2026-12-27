using System.Runtime.Serialization;

namespace Backgammon.Server.Services.Data.Match
{
    [DataContract]
    public class MatchResult
    {
        private const int UnassignedPlayerId = 0;

        [DataMember]
        public int WinnerPlayerId { get; set; }

        [DataMember]
        public int LoserPlayerId { get; set; }

        [DataMember]
        public MatchEndReason Reason { get; set; }

        [DataMember]
        public bool PointsCredited { get; set; }

        [DataMember]
        public int PointsAwarded { get; set; }

        [DataMember]
        public bool IsSavePending { get; set; }

        public MatchResult()
        {
            WinnerPlayerId = UnassignedPlayerId;
            LoserPlayerId = UnassignedPlayerId;
            Reason = MatchEndReason.None;
        }
    }
}
