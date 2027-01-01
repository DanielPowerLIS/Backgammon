using System;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Match;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.MatchReference;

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
        private const string SessionId = "session-match";
        private const string RoomId = "ABC123";

        [TestCleanup]
        public void ClearLobbyAndSession()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void CanStartMatch_HostWithGuest_ReturnsTrue()
        {
            var controller = new MatchController();
            SetLobbyAndSession(HostPlayerId, GuestPlayerId);

            bool canStart = controller.CanStartMatch();

            Assert.IsTrue(canStart);
        }

        [TestMethod]
        public void CanStartMatch_HostWithoutGuest_ReturnsFalse()
        {
            var controller = new MatchController();
            SetLobbyAndSession(HostPlayerId, EmptyGuestSlot);

            bool canStart = controller.CanStartMatch();

            Assert.IsFalse(canStart);
        }

        [TestMethod]
        public void CanStartMatch_GuestWithHost_ReturnsFalse()
        {
            var controller = new MatchController();
            SetLobbyAndSession(GuestPlayerId, GuestPlayerId);

            bool canStart = controller.CanStartMatch();

            Assert.IsFalse(canStart);
        }

        [TestMethod]
        [DataRow(HostPlayerId, true)]
        [DataRow(GuestPlayerId, false)]
        public void IsLobbyHost_UsesCurrentPlayerInsteadOfGuestSlot(int playerId, bool expected)
        {
            SetLobbyAndSession(playerId, GuestPlayerId);
            var controller = new MatchController();

            bool isHost = controller.IsLobbyHost();

            Assert.AreEqual(expected, isHost);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task FindActiveMatchAsync_ForwardsSessionAndReturnsServiceResult(bool found)
        {
            SetLobbyAndSession(HostPlayerId, GuestPlayerId);
            MatchSession expected = found ? new MatchSession { MatchId = "match-1" } : null;
            string searchedSession = null;
            Task<MatchSession> Find(string session)
            {
                searchedSession = session;
                return Task.FromResult(expected);
            }
            var controller = new MatchController(Find, null, null);

            MatchSession actual = await controller.FindActiveMatchAsync();

            Assert.AreEqual((SessionId, expected), (searchedSession, actual));
        }

        [TestMethod]
        public async Task StartMatchAsync_UsesCurrentLobbyAndSession()
        {
            SetLobbyAndSession(HostPlayerId, GuestPlayerId);
            var expected = new MatchSession { MatchId = "match-1" };
            (string Session, string Room) sent = default;
            Task<MatchSession> Start(string session, string room)
            {
                sent = (session, room);
                return Task.FromResult(expected);
            }
            var controller = new MatchController(null, Start, null);

            MatchSession actual = await controller.StartMatchAsync();

            Assert.AreEqual(((SessionId, RoomId), expected), (sent, actual));
        }

        [TestMethod]
        public async Task JoinMatchAsync_ForwardsRoomAndMatchFromNotification()
        {
            SetLobbyAndSession(GuestPlayerId, GuestPlayerId);
            var expected = new MatchSession { RoomId = "XYZ123", MatchId = "match-2" };
            (string Session, string Room, string Match) sent = default;
            Task<MatchSession> Join(string session, string room, string match)
            {
                sent = (session, room, match);
                return Task.FromResult(expected);
            }
            var controller = new MatchController(null, null, Join);

            MatchSession actual = await controller.JoinMatchAsync(expected.RoomId, expected.MatchId);

            Assert.AreEqual(((SessionId, "XYZ123", "match-2"), expected), (sent, actual));
        }

        [TestMethod]
        public async Task StartMatchAsync_WhenLobbyIsMissing_StopsBeforeContactingServer()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
            LobbyContext.ClearLobby();
            var controller = new MatchController(null, (session, room) => throw new InvalidOperationException(), null);

            await Assert.ThrowsAsync<NullReferenceException>(controller.StartMatchAsync);
        }

        private static void SetLobbyAndSession(int currentPlayerId, int lobbyGuestId)
        {
            LobbyContext.SaveLobby(new PreinitiationLobby
            {
                RoomId = RoomId,
                HostPlayerId = HostPlayerId,
                GuestPlayerId = lobbyGuestId
            });
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = currentPlayerId, SessionId = SessionId });
        }
    }
}
