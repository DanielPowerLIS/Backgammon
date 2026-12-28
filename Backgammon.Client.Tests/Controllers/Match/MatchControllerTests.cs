using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Match;
using Backgammon.Client.Controllers.Session;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Tests.Controllers.Match
{
    [TestClass]
    [DoNotParallelize]
    public sealed class MatchControllerTests
    {
        private const int HostPlayerId = 1;
        private const int GuestPlayerId = 2;
        private const int EmptyGuestSlot = 0;

        [TestCleanup]
        public void ClearLobbyAndSession()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        // CP-058.
        [TestMethod]
        public void CanStartMatch_HostWithGuest_ReturnsTrue()
        {
            var controller = new MatchController();
            SetLobbyAndSession(HostPlayerId, GuestPlayerId);

            bool canStart = controller.CanStartMatch();

            Assert.IsTrue(canStart);
        }

        // CP-059.
        [TestMethod]
        public void CanStartMatch_HostWithoutGuest_ReturnsFalse()
        {
            var controller = new MatchController();
            SetLobbyAndSession(HostPlayerId, EmptyGuestSlot);

            bool canStart = controller.CanStartMatch();

            Assert.IsFalse(canStart);
        }

        // CP-060.
        [TestMethod]
        public void CanStartMatch_GuestWithHost_ReturnsFalse()
        {
            var controller = new MatchController();
            SetLobbyAndSession(GuestPlayerId, GuestPlayerId);

            bool canStart = controller.CanStartMatch();

            Assert.IsFalse(canStart);
        }

        private static void SetLobbyAndSession(int currentPlayerId, int lobbyGuestId)
        {
            LobbyContext.SaveLobby(new PreinitiationLobby
            {
                HostPlayerId = HostPlayerId,
                GuestPlayerId = lobbyGuestId
            });
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = currentPlayerId });
        }
    }
}
