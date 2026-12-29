using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.LeaderboardReference;

namespace Backgammon.Client.Controllers.Leaderboard
{
    internal class LeaderboardController
    {
        private readonly LeaderboardClient _leaderboardClient;

        public LeaderboardController()
            : this(new LeaderboardClient())
        {
        }

        internal LeaderboardController(LeaderboardClient leaderboardClient)
        {
            _leaderboardClient = leaderboardClient;
        }

        public Task<PlayerStanding[]> GetLeaderboardAsync()
        {
            Task<PlayerStanding[]> leaderboardTask = _leaderboardClient.GetLeaderboardAsync();

            return leaderboardTask;
        }
    }
}
