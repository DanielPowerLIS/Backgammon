using System;
using System.Data.Entity.Core;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class PreinitiationServiceTests : LobbyTestBase
    {
        public enum RejectedJoin
        {
            MissingRoom,
            HostAsGuest,
            FullRoom,
            KickedGuest
        }

        public enum HostCallbackFailure
        {
            ConnectionLost,
            Timeout,
            Disposed
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void CreateLobby_WithValidSession_PublishesHostAndResolvesRegisteredAvatar(bool guest)
        {
            const int registeredPlayerId = 910083;
            var sessions = new PlayerSessionManager();
            PlayerSession host = guest ? sessions.CreateGuestSession() :
                sessions.CreateSession(registeredPlayerId, "Rosa");
            var callback = new LobbyCloseRecorder();
            int requestedPlayerId = 0;
            byte[] ReadAvatar(int playerId)
            {
                requestedPlayerId = playerId;
                return new byte[] { 1, 2, 3 };
            }
            var service = new PreinitiationService(ReadAvatar, () => callback);
            Lobby lobby = null;

            try
            {
                lobby = service.CreateLobby(host.SessionId);
                int expectedRequest = guest ? 0 : host.PlayerId;
                int expectedAvatarLength = guest ? 0 : 3;

                Assert.AreEqual((host.PlayerId, host.Username, expectedRequest, expectedAvatarLength, 6),
                    (lobby.HostPlayerId, lobby.HostUsername, requestedPlayerId, lobby.HostAvatarBytes.Length, lobby.RoomId.Length));
            }
            finally
            {
                if (lobby != null)
                {
                    LobbyManager.LeaveRoomAsHost(host, lobby.RoomId);
                }
                sessions.RemoveSession(host.SessionId);
            }
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void OpenLobby_WithNoSession_ReturnsSessionExpiredBeforeUsingCallback(bool create)
        {
            var service = new PreinitiationService(UnexpectedAvatarLookup, UnexpectedCallback);
            string GetCode()
            {
                if (create)
                {
                    return ServiceFaultCode.Read<PreinitiationFault>(() => service.CreateLobby(null), fault => fault.ErrorCode);
                }

                return ServiceFaultCode.Read<PreinitiationFault>(
                    () => service.JoinLobby(Guid.NewGuid().ToString(), TestRoom.RoomId), fault => fault.ErrorCode);
            }

            string code = GetCode();

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("AB123")]
        [DataRow("ABC123 ")]
        [DataRow("abc123")]
        [DataRow("A_C123")]
        public void JoinLobby_WithInvalidCode_RejectsBeforeOpeningCallback(string roomCode)
        {
            var service = new PreinitiationService(UnexpectedAvatarLookup, UnexpectedCallback);

            string code = ServiceFaultCode.Read<PreinitiationFault>(
                () => service.JoinLobby(TestRoom.Guest.Session.SessionId, roomCode), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRoomCode, code);
        }

        [TestMethod]
        public void JoinLobby_WithOpenGuestSlot_AssignsPlayerAndNotifiesHost()
        {
            var service = new PreinitiationService(UnexpectedAvatarLookup, () => TestRoom.GuestNotifications);
            PlayerSession guest = TestRoom.Guest.Session;

            Lobby lobby = service.JoinLobby(guest.SessionId, TestRoom.RoomId);

            Assert.AreEqual((TestRoom.RoomId, guest.PlayerId, guest.Username, guest.PlayerId),
                (lobby.RoomId, lobby.GuestPlayerId, lobby.GuestUsername, TestRoom.HostNotifications.UpdatedGuestPlayerIds[0]));
        }

        [TestMethod]
        [DataRow(RejectedJoin.MissingRoom, ErrorCodes.LobbyNotFound)]
        [DataRow(RejectedJoin.HostAsGuest, ErrorCodes.HostCannotJoinAsGuest)]
        [DataRow(RejectedJoin.FullRoom, ErrorCodes.LobbyFull)]
        [DataRow(RejectedJoin.KickedGuest, ErrorCodes.PlayerKicked)]
        public void JoinLobby_WhenManagerRejectsGuest_ExposesSpecificServiceFault(RejectedJoin rejection, string expectedCode)
        {
            var service = new PreinitiationService(UnexpectedAvatarLookup, () => TestRoom.GuestNotifications);
            PlayerSession player = PrepareRejectedJoin(rejection);

            string code = ServiceFaultCode.Read<PreinitiationFault>(
                () => service.JoinLobby(player.SessionId, TestRoom.RoomId), fault => fault.ErrorCode);

            Assert.AreEqual(expectedCode, code);
        }

        [TestMethod]
        [DataRow(HostCallbackFailure.ConnectionLost)]
        [DataRow(HostCallbackFailure.Timeout)]
        [DataRow(HostCallbackFailure.Disposed)]
        public void JoinLobby_WhenHostCannotBeNotified_RollsBackGuestSlot(HostCallbackFailure failure)
        {
            LobbyPlayer host = TestRoom.CreatePlayer();
            var callback = new FailingHostCallback(failure);
            Lobby lobby = LobbyManager.CreateRoom(host, callback);
            var service = new PreinitiationService(UnexpectedAvatarLookup, () => TestRoom.GuestNotifications);
            PlayerSession guest = TestRoom.Guest.Session;

            try
            {
                string code = ServiceFaultCode.Read<PreinitiationFault>(
                    () => service.JoinLobby(guest.SessionId, lobby.RoomId), fault => fault.ErrorCode);

                Lobby storedLobby = LobbyManager.FindSavedLobbySession(lobby.RoomId).RoomData;
                Assert.AreEqual((ErrorCodes.ServiceUnavailable, 0, false),
                    (code, storedLobby.GuestPlayerId, storedLobby.IsFull));
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(host.Session, lobby.RoomId);
            }
        }

        [TestMethod]
        public void CreateLobby_WhenAvatarStorageFails_ReturnsServiceUnavailable()
        {
            var sessions = new PlayerSessionManager();
            PlayerSession host = sessions.CreateSession(910084, "Alex");
            var error = new EntityException("Profile storage is unavailable.");
            var service = new PreinitiationService(id => throw error, UnexpectedCallback);

            try
            {
                string code = ServiceFaultCode.Read<PreinitiationFault>(
                    () => service.CreateLobby(host.SessionId), fault => fault.ErrorCode);

                Assert.AreEqual(ErrorCodes.ServiceUnavailable, code);
            }
            finally
            {
                sessions.RemoveSession(host.SessionId);
            }
        }

        private PlayerSession PrepareRejectedJoin(RejectedJoin rejection)
        {
            switch (rejection)
            {
                case RejectedJoin.MissingRoom:
                    LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, TestRoom.RoomId);
                    return TestRoom.Guest.Session;
                case RejectedJoin.HostAsGuest:
                    return TestRoom.Host.Session;
                case RejectedJoin.FullRoom:
                    TestRoom.JoinGuest();
                    return TestRoom.CreatePlayer().Session;
                case RejectedJoin.KickedGuest:
                    TestRoom.JoinGuest();
                    LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);
                    return TestRoom.Guest.Session;
                default:
                    throw new ArgumentOutOfRangeException(nameof(rejection));
            }
        }

        private static byte[] UnexpectedAvatarLookup(int id)
        {
            throw new InvalidOperationException("Guest lobby access must not query registered avatars.");
        }

        private static IPreinitiationCallback UnexpectedCallback()
        {
            throw new InvalidOperationException("The service should reject the request before obtaining the callback.");
        }

        private sealed class FailingHostCallback : IPreinitiationCallback
        {
            private readonly HostCallbackFailure _failure;

            public FailingHostCallback(HostCallbackFailure failure)
            {
                _failure = failure;
            }

            public void OnLobbyUpdated(Lobby lobby)
            {
                switch (_failure)
                {
                    case HostCallbackFailure.ConnectionLost:
                        throw new CommunicationException("The host disconnected.");
                    case HostCallbackFailure.Timeout:
                        throw new TimeoutException("The host callback timed out.");
                    case HostCallbackFailure.Disposed:
                        throw new ObjectDisposedException(nameof(FailingHostCallback));
                    default:
                        throw new ArgumentOutOfRangeException(nameof(_failure));
                }
            }

            public void OnCloseLobby(bool wasKicked, LobbyCloseReason reason)
            {
            }

            public void OnMatchStarted(string roomId, string matchId)
            {
            }
        }
    }
}
