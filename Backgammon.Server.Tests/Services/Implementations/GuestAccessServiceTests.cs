using System;
using System.Collections.Generic;
using System.Security.Cryptography;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class GuestAccessServiceTests
    {
        private readonly GuestAccessService _service = new GuestAccessService();
        private readonly PlayerSessionManager _sessions = new PlayerSessionManager();
        private readonly List<string> _sessionIds = new List<string>();

        [TestCleanup]
        public void CloseGuestSessions()
        {
            foreach (string sessionId in _sessionIds)
            {
                _sessions.RemoveSession(sessionId);
            }
        }

        [TestMethod]
        public void AccessAsGuest_NewVisitor_RegistersAnIdleGuestSession()
        {
            PlayerSession guest = OpenGuestSession();

            PlayerSession stored = _sessions.GetSession(guest.SessionId, registerActivity: false);
            Assert.AreEqual((guest.PlayerId, true, false), (stored.PlayerId, stored.IsGuest, stored.IsPlaying));
        }

        [TestMethod]
        public void AccessAsGuest_SecondVisitor_AssignsDifferentPlayerId()
        {
            PlayerSession firstGuest = OpenGuestSession();

            PlayerSession secondGuest = OpenGuestSession();

            Assert.AreNotEqual(firstGuest.PlayerId, secondGuest.PlayerId);
        }

        [TestMethod]
        public void AccessAsGuest_NewVisitor_UsesGuestPlayerIdRange()
        {
            PlayerSession session = OpenGuestSession();

            Assert.IsLessThan(0, session.PlayerId);
        }

        [TestMethod]
        public void AccessAsGuest_NewVisitor_ReturnsSessionWithFutureExpiration()
        {
            PlayerSession session = OpenGuestSession();

            Assert.IsGreaterThan(DateTime.UtcNow, session.ExpiresAtUtc);
        }

        [TestMethod]
        public void AccessAsGuest_ChangingReturnedUsername_DoesNotModifyStoredSession()
        {
            PlayerSession session = OpenGuestSession();
            string expectedName = session.Username;

            session.Username = "Changed by caller";

            Assert.AreEqual(expectedName, _sessions.GetSession(session.SessionId, false).Username);
        }

        [TestMethod]
        public void AccessAsGuest_RegisteredPlayerAlreadySignedIn_PreservesAccountSession()
        {
            PlayerSession existing = _sessions.CreateSession(920071, "Rosa");
            _sessionIds.Add(existing.SessionId);

            OpenGuestSession();
            PlayerSession saved = _sessions.GetSession(existing.SessionId, false);

            Assert.AreEqual((existing.PlayerId, false), (saved.PlayerId, saved.IsGuest));
        }

        [TestMethod]
        public void AccessAsGuest_GuestCreatesLobby_UsesGuestIdentityAsHost()
        {
            PlayerSession guest = OpenGuestSession();
            var callback = new LobbyCloseRecorder();
            var preinitiation = new PreinitiationService(id => throw new InvalidOperationException(), () => callback);

            Lobby lobby = preinitiation.CreateLobby(guest.SessionId);

            try
            {
                Assert.AreEqual((guest.PlayerId, guest.Username), (lobby.HostPlayerId, lobby.HostUsername));
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(guest, lobby.RoomId);
            }
        }

        [TestMethod]
        public void AccessAsGuest_TwoVisitorsCanJoinSameLobbyAsDifferentPlayers()
        {
            PlayerSession host = OpenGuestSession();
            PlayerSession guest = OpenGuestSession();
            var callback = new LobbyCloseRecorder();
            var preinitiation = new PreinitiationService(id => throw new InvalidOperationException(), () => callback);
            Lobby lobby = preinitiation.CreateLobby(host.SessionId);

            try
            {
                Lobby joined = preinitiation.JoinLobby(guest.SessionId, lobby.RoomId);

                Assert.AreEqual((host.PlayerId, guest.PlayerId), (joined.HostPlayerId, joined.GuestPlayerId));
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(host, lobby.RoomId);
            }
        }

        [TestMethod]
        public void AccessAsGuest_AfterAnotherGuestLogsOut_KeepsNewSessionAvailable()
        {
            PlayerSession first = OpenGuestSession();
            new LogOutService().LogOut(first.SessionId);

            PlayerSession second = OpenGuestSession();

            Assert.AreEqual(second.PlayerId, _sessions.GetProfileId(second.SessionId));
        }

        [TestMethod]
        public void AccessAsGuest_WhenSessionIssuanceFails_ReturnsServiceUnavailable()
        {
            var service = new GuestAccessService(() => throw new CryptographicException("Token issuance failed."));

            string code = ServiceFaultCode.Read<GuestAccessFault>(() => service.AccessAsGuest(), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
        }

        private PlayerSession OpenGuestSession()
        {
            PlayerSession session = _service.AccessAsGuest();
            _sessionIds.Add(session.SessionId);
            return session;
        }
    }
}
