using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.Controllers.Session;

using GuestPlayerSession = Backgammon.Client.GuestAccessReference.PlayerSession;
using PlayerSession = Backgammon.Client.AuthenticationReference.PlayerSession;

namespace Backgammon.Client.Controllers.GuestAccess
{
    internal class GuestAccessController
    {
        private readonly GuestAccessClient _guestAccessClient;

        public GuestAccessController()
            : this(new GuestAccessClient())
        {
        }

        internal GuestAccessController(GuestAccessClient guestAccessClient)
        {
            _guestAccessClient = guestAccessClient;
        }

        public async Task AccessAsGuestAsync()
        {
            GuestPlayerSession guestSession = await _guestAccessClient.AccessAsGuestAsync();

            PlayerSession playerSession = CreatePlayerSession(guestSession);

            PlayerSessionContext.SaveSession(playerSession);
        }

        private PlayerSession CreatePlayerSession(GuestPlayerSession guestSession)
        {
            var playerSession = new PlayerSession
            {
                SessionId = guestSession.SessionId,
                PlayerId = guestSession.PlayerId,
                Username = guestSession.Username,
                IsGuest = guestSession.IsGuest,
                ExpiresAtUtc = guestSession.ExpiresAtUtc,
                IsPlaying = guestSession.IsPlaying
            };

            return playerSession;
        }
    }
}
