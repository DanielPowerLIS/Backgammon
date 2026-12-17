using System;

namespace Backgammon.Server.Services.Data.Match
{
    public class CompletedMatch
    {
        public Guid MatchId { get; set; }
        public int WinnerProfileId { get; set; }
        public int SharedPot { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public DateTime EndedAtUtc { get; set; }

    }
}
