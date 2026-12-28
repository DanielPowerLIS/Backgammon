using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class LobbyServiceTests : LobbyTestBase
    {
        private const int EmptyGuestSlot = 0;

        // CP-006.
        [TestMethod]
        public void LeaveLobby_HostLeaves_NotifiesGuestWithHostLeft()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();
            var expected = new[] { LobbyCloseReason.HostLeft };

            service.LeaveLobby(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            CollectionAssert.AreEqual(expected, TestRoom.GuestNotifications.CloseReasons);
        }

        // CP-111.
        [TestMethod]
        public void LeaveLobby_GuestLeaves_NotifiesHostOfEmptyGuestSlot()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();

            service.LeaveLobby(TestRoom.Guest.Session.SessionId, TestRoom.RoomId);

            CollectionAssert.AreEqual(new[] { EmptyGuestSlot }, TestRoom.HostNotifications.UpdatedGuestPlayerIds);
        }

        // CP-112.
        [TestMethod]
        public void LeaveLobby_GuestLeaves_AllowsAnotherGuestToJoin()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();
            LobbyPlayer nextGuest = TestRoom.CreatePlayer();
            var callback = new LobbyCloseRecorder();

            service.LeaveLobby(TestRoom.Guest.Session.SessionId, TestRoom.RoomId);

            LobbySession room = LobbyManager.JoinRoom(nextGuest, TestRoom.RoomId, callback);
            Assert.AreEqual(nextGuest.Session.PlayerId, room.RoomData.GuestPlayerId);
        }

        // CP-113.
        [TestMethod]
        public void KickGuest_HostRemovesGuest_NotifiesGuestWithPlayerKicked()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();

            service.KickGuest(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            CollectionAssert.AreEqual(
                new[] { LobbyCloseReason.PlayerKicked }, TestRoom.GuestNotifications.CloseReasons);
        }

        // CP-114.
        [TestMethod]
        public void KickGuest_RequestFromGuest_ReturnsAccessDenied()
        {
            TestRoom.JoinGuest();
            var service = new LobbyService();
            string guestSessionId = TestRoom.Guest.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string code = ServiceFaultCode.Read<LobbyFault>(
                () => service.KickGuest(guestSessionId, roomId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        // CP-115.
        [TestMethod]
        public void LeaveLobby_PlayerOutsideLobby_ReturnsAccessDenied()
        {
            var service = new LobbyService();
            string outsiderSessionId = TestRoom.Guest.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string code = ServiceFaultCode.Read<LobbyFault>(
                () => service.LeaveLobby(outsiderSessionId, roomId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        // CP-116.
        [TestMethod]
        public void LeaveLobby_AlreadyClosedRoom_ReturnsLobbyLeaveFailed()
        {
            var service = new LobbyService();
            string hostSessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;
            service.LeaveLobby(hostSessionId, roomId);

            string code = ServiceFaultCode.Read<LobbyFault>(
                () => service.LeaveLobby(hostSessionId, roomId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.LobbyLeaveFailed, code);
        }
    }
}
