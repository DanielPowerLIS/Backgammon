using System;
using System.Threading.Tasks;

using Backgammon.Client.GuestAccessReference;
using Backgammon.Client.LeaderboardReference;
using Backgammon.Client.LogOutReference;

namespace Backgammon.Client.Tests.Communication
{
    internal sealed class RecordingSessionServices : RecordedServiceCall, IGuestAccessService, ILeaderboardService, ILogOutService
    {
        Task<GuestAccessReference.PlayerSession> IGuestAccessService.AccessAsGuestAsync()
        {
            return Respond<GuestAccessReference.PlayerSession>(nameof(IGuestAccessService.AccessAsGuestAsync));
        }

        GuestAccessReference.PlayerSession IGuestAccessService.AccessAsGuest() => throw new NotSupportedException();

        Task<LeaderboardReference.PlayerStanding[]> ILeaderboardService.GetLeaderboardAsync()
        {
            return Respond<LeaderboardReference.PlayerStanding[]>(nameof(ILeaderboardService.GetLeaderboardAsync));
        }

        LeaderboardReference.PlayerStanding[] ILeaderboardService.GetLeaderboard() => throw new NotSupportedException();

        Task ILogOutService.LogOutAsync(string sessionId)
        {
            return Respond(nameof(ILogOutService.LogOutAsync), sessionId);
        }

        void ILogOutService.LogOut(string sessionId) => throw new NotSupportedException();
    }
}
