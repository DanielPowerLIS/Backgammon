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
        [TestMethod]
        public void CancelJoin_WithDifferentPlayerId_PreservesCurrentGuest()
        {
            TestRoom.JoinGuest();
            LobbySession room = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            LobbyPlayer outsider = TestRoom.CreatePlayer();

            LobbyManager.CancelJoin(room, outsider.Session.PlayerId);

            Assert.AreEqual(TestRoom.Guest.Session.PlayerId, room.RoomData.GuestPlayerId);
        }

        [TestMethod]
        public void LeaveRoomAsGuest_DuringPreparation_RemovesPendingMatch()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));

            LobbyManager.LeaveRoomAsGuest(TestRoom.Guest.Session, TestRoom.RoomId);

            Assert.IsNull(MatchManager.FindActiveMatch(match.Session.HostPlayerId));
        }

        [TestMethod]
        public void LeaveRoomAsGuest_ClearsChatForNextGuest()
        {
            TestRoom.JoinGuest();
            LobbyManager.SendMessage(TestRoom.Guest.Session, TestRoom.RoomId, "Previous conversation.");

            LobbyManager.LeaveRoomAsGuest(TestRoom.Guest.Session, TestRoom.RoomId);

            LobbySession updated = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            Assert.IsEmpty(updated.ChatMessages);
        }

        [TestMethod]
        public void JoinRoom_AvailableGuestSlot_AssignsGuest()
        {
            int expectedGuestId = TestRoom.Guest.Session.PlayerId;

            LobbySession joinedRoom = LobbyManager.JoinRoom(
                TestRoom.Guest, TestRoom.RoomId, TestRoom.GuestNotifications);

            Assert.AreEqual(expectedGuestId, joinedRoom.RoomData.GuestPlayerId);
        }

        [TestMethod]
        public void JoinRoom_UnknownRoom_ThrowsKeyNotFoundException()
        {
            string roomId = TestRoom.RoomId;
            LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, roomId);

            Assert.Throws<KeyNotFoundException>(() =>
                LobbyManager.JoinRoom(TestRoom.Guest, roomId, TestRoom.GuestNotifications));
        }

        [TestMethod]
        public void JoinRoom_FullRoom_ThrowsLobbyFullException()
        {
            TestRoom.JoinGuest();
            LobbyPlayer thirdPlayer = TestRoom.CreatePlayer();
            var notifications = new LobbyCloseRecorder();

            Assert.Throws<LobbyFullException>(() =>
                LobbyManager.JoinRoom(thirdPlayer, TestRoom.RoomId, notifications));
        }

        [TestMethod]
        public void JoinRoom_HostAsGuest_ThrowsUnauthorizedAccessException()
        {
            LobbyPlayer host = TestRoom.Host;

            Assert.Throws<UnauthorizedAccessException>(() =>
                LobbyManager.JoinRoom(host, TestRoom.RoomId, TestRoom.HostNotifications));
        }

        [TestMethod]
        public void JoinRoom_KickedPlayer_ThrowsSecurityException()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            Assert.Throws<SecurityException>(() =>
                LobbyManager.JoinRoom(TestRoom.Guest, TestRoom.RoomId, TestRoom.GuestNotifications));
        }

        [TestMethod]
        public void CloseRoomIfPreparationExpired_ExpiredPreparation_RemovesLobby()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            string roomId = TestRoom.RoomId;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.Throws<KeyNotFoundException>(() => LobbyManager.FindSavedLobbySession(roomId));
        }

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

            Assert.AreSequenceEqual(expected, actual, SequenceOrder.InAnyOrder);
        }

        [TestMethod]
        public void KickGuest_OccupiedRoom_ClearsGuestSlot()
        {
            TestRoom.JoinGuest();

            LobbySession updated = LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            Assert.AreEqual(0, updated.RoomData.GuestPlayerId);
        }

        [TestMethod]
        public void KickGuest_GuestHasAvatar_ClearsGuestImage()
        {
            TestRoom.Guest.AvatarBytes = new byte[] { 1, 2, 3 };
            TestRoom.JoinGuest();

            LobbySession updated = LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            Assert.IsEmpty(updated.RoomData.GuestAvatarBytes);
        }

        [TestMethod]
        public void KickGuest_GuestSubscribed_ClearsSavedCallback()
        {
            TestRoom.JoinGuest();

            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            LobbySession saved = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            Assert.IsNull(saved.GuestCallback);
        }

        [TestMethod]
        public void KickGuest_ChatHasMessages_ClearsHistory()
        {
            TestRoom.JoinGuest();
            LobbyManager.SendMessage(TestRoom.Guest.Session, TestRoom.RoomId, "Old message");

            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);

            LobbySession saved = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            Assert.IsEmpty(saved.ChatMessages);
        }

        [TestMethod]
        public void JoinRoom_KickedAccountInNewSession_RemainsBlocked()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);
            var sessions = new PlayerSessionManager();
            var newSession = sessions.CreateSession(TestRoom.Guest.Session.PlayerId, "SamePlayer");
            var returningPlayer = new LobbyPlayer { Session = newSession, AvatarBytes = Array.Empty<byte>() };

            try
            {
                Assert.Throws<SecurityException>(() =>
                    LobbyManager.JoinRoom(returningPlayer, TestRoom.RoomId, TestRoom.GuestNotifications));
            }
            finally
            {
                sessions.RemoveSession(newSession.SessionId);
            }
        }

        [TestMethod]
        public void JoinRoom_KickedPlayerInNewRoom_CanJoin()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);
            LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, TestRoom.RoomId);
            Lobby newRoom = LobbyManager.CreateRoom(TestRoom.Host, TestRoom.HostNotifications);

            try
            {
                LobbySession joined = LobbyManager.JoinRoom(
                    TestRoom.Guest, newRoom.RoomId, TestRoom.GuestNotifications);

                Assert.AreEqual(TestRoom.Guest.Session.PlayerId, joined.RoomData.GuestPlayerId);
            }
            finally
            {
                LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, newRoom.RoomId);
            }
        }

        [TestMethod]
        public void JoinRoom_AfterKick_DifferentPlayerCanFillSlot()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);
            LobbyPlayer replacement = TestRoom.CreatePlayer();

            LobbySession joined = LobbyManager.JoinRoom(
                replacement, TestRoom.RoomId, new LobbyCloseRecorder());

            Assert.AreEqual(replacement.Session.PlayerId, joined.RoomData.GuestPlayerId);
        }

        [TestMethod]
        public void KickGuest_GuestRequestsKick_RejectsAccess()
        {
            TestRoom.JoinGuest();

            Assert.Throws<UnauthorizedAccessException>(() =>
                LobbyManager.KickGuest(TestRoom.Guest.Session, TestRoom.RoomId));
        }

        [TestMethod]
        public void KickGuest_EmptyRoom_RejectsRequest()
        {
            Assert.Throws<ArgumentException>(() =>
                LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId));
        }

        [TestMethod]
        public void JoinRoom_AfterKickAndClose_OldCodeIsInvalid()
        {
            TestRoom.JoinGuest();
            LobbyManager.KickGuest(TestRoom.Host.Session, TestRoom.RoomId);
            LobbyManager.LeaveRoomAsHost(TestRoom.Host.Session, TestRoom.RoomId);
            LobbyPlayer player = TestRoom.CreatePlayer();

            Assert.Throws<KeyNotFoundException>(() =>
                LobbyManager.JoinRoom(player, TestRoom.RoomId, new LobbyCloseRecorder()));
        }
    }
}
