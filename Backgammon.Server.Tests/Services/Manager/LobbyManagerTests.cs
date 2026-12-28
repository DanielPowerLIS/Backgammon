using System;
using System.Collections.Generic;
using System.Security;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class LobbyManagerTests : LobbyTestBase
    {
        // CP-001.
        [TestMethod]
        public void JoinRoom_AvailableGuestSlot_AssignsGuest()
        {
            int expectedGuestId = TestRoom.Guest.Session.PlayerId;

            LobbySession joinedRoom = LobbyManager.JoinRoom(
                TestRoom.Guest, TestRoom.RoomId, TestRoom.GuestNotifications);

            Assert.AreEqual(expectedGuestId, joinedRoom.RoomData.GuestPlayerId);
        }

        // CP-002.
        [TestMethod]
        public void JoinRoom_UnknownRoom_ThrowsKeyNotFoundException()
        {
            string roomId = TestRoom.RoomId;
            LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, roomId);

            Assert.Throws<KeyNotFoundException>(() =>
                LobbyManager.JoinRoom(TestRoom.Guest, roomId, TestRoom.GuestNotifications));
        }

        // CP-003.
        [TestMethod]
        public void JoinRoom_FullRoom_ThrowsLobbyFullException()
        {
            TestRoom.JoinGuest();
            LobbyPlayer thirdPlayer = TestRoom.CreatePlayer();
            var notifications = new LobbyCloseRecorder();

            Assert.Throws<LobbyFullException>(() =>
                LobbyManager.JoinRoom(thirdPlayer, TestRoom.RoomId, notifications));
        }

        // CP-004.
        [TestMethod]
        public void JoinRoom_HostAsGuest_ThrowsUnauthorizedAccessException()
        {
            LobbyPlayer host = TestRoom.Host;

            Assert.Throws<UnauthorizedAccessException>(() =>
                LobbyManager.JoinRoom(host, TestRoom.RoomId, TestRoom.HostNotifications));
        }

        // CP-005.
        [TestMethod]
        public void JoinRoom_KickedPlayer_ThrowsSecurityException()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            Assert.Throws<SecurityException>(() =>
                LobbyManager.JoinRoom(TestRoom.Guest, TestRoom.RoomId, TestRoom.GuestNotifications));
        }

        // CP-008.
        [TestMethod]
        public void CloseRoomIfPreparationExpired_ExpiredPreparation_RemovesLobby()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            string roomId = TestRoom.RoomId;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.Throws<KeyNotFoundException>(() => LobbyManager.FindSavedLobbySession(roomId));
        }

        // CP-009.
        [TestMethod]
        public void CloseRoomIfPreparationExpired_ExpiredPreparation_NotifiesBothPlayers()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            int hostId = TestRoom.Host.Session.PlayerId;
            int guestId = TestRoom.Guest.Session.PlayerId;
            var expected = new[]
            {
                (hostId, LobbyCloseReason.PreparationTimedOut),
                (guestId, LobbyCloseReason.PreparationTimedOut)
            };

            LobbyManager.CloseRoomIfPreparationExpired(match);

            var actual = new List<(int PlayerId, LobbyCloseReason Reason)>();
            foreach (LobbyCloseReason reason in TestRoom.HostNotifications.CloseReasons)
            {
                actual.Add((hostId, reason));
            }

            foreach (LobbyCloseReason reason in TestRoom.GuestNotifications.CloseReasons)
            {
                actual.Add((guestId, reason));
            }

            CollectionAssert.AreEquivalent(expected, actual);
        }
    }
}
