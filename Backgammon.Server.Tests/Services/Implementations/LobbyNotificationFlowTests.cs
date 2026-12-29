using System;
using System.Collections.Generic;
using System.ServiceModel;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class LobbyNotificationFlowTests : LobbyTestBase
    {
        [TestMethod]
        [TestCategory("Exception")]
        public void LeaveLobby_WhitespaceRoomCode_ReturnsDepartureFault()
        {
            var service = new LobbyService();

            string error = ReadLobbyFault(() => service.LeaveLobby(TestRoom.Host.Session.SessionId, "   "));

            Assert.AreEqual(ErrorCodes.LobbyLeaveFailed, error);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void KickGuest_WhitespaceRoomCode_ReturnsInvalidRequest()
        {
            var service = new LobbyService();

            string error = ReadLobbyFault(() => service.KickGuest(TestRoom.Host.Session.SessionId, "   "));

            Assert.AreEqual(ErrorCodes.InvalidRequest, error);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void LeaveLobby_HostAlone_ClosesRoomWithoutGuestCallback()
        {
            var service = new LobbyService();
            service.LeaveLobby(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            Assert.ThrowsExactly<KeyNotFoundException>(() => LobbyManager.FindSavedLobbySession(TestRoom.RoomId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Connection)]
        [DataRow(DeliveryFailure.Timeout)]
        [DataRow(DeliveryFailure.Disposed)]
        public void KickGuest_GuestNotificationFails_StillNotifiesHostOfVacancy(DeliveryFailure failure)
        {
            TestRoom.JoinGuest();
            TestRoom.GuestNotifications.CloseError = ErrorFor(failure);
            var service = new LobbyService();

            service.KickGuest(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            Assert.AreSequenceEqual(new[] { 0 }, TestRoom.HostNotifications.UpdatedGuestPlayerIds);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Connection)]
        [DataRow(DeliveryFailure.Timeout)]
        [DataRow(DeliveryFailure.Disposed)]
        public void LeaveLobby_HostNotificationFails_RoomStillAcceptsAnotherGuest(DeliveryFailure failure)
        {
            TestRoom.JoinGuest();
            TestRoom.HostNotifications.UpdateError = ErrorFor(failure);
            var service = new LobbyService();

            service.LeaveLobby(TestRoom.Guest.Session.SessionId, TestRoom.RoomId);

            LobbyPlayer nextGuest = TestRoom.CreatePlayer();
            LobbySession room = LobbyManager.JoinRoom(nextGuest, TestRoom.RoomId, new LobbyCloseRecorder());
            Assert.AreEqual(nextGuest.Session.PlayerId, room.RoomData.GuestPlayerId);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Connection)]
        [DataRow(DeliveryFailure.Timeout)]
        [DataRow(DeliveryFailure.Disposed)]
        public void PreparationExpires_HostNotificationFails_GuestStillReceivesReason(DeliveryFailure failure)
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            TestRoom.HostNotifications.CloseError = ErrorFor(failure);

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreSequenceEqual(new[] { LobbyCloseReason.PreparationTimedOut }, TestRoom.GuestNotifications.CloseReasons);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void PreparationExpires_RoomWasAlreadyClosed_DoesNotSendTimeoutNotice()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            var service = new LobbyService();
            service.LeaveLobby(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreSequenceEqual(new[] { LobbyCloseReason.HostLeft }, TestRoom.GuestNotifications.CloseReasons);
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(DeliveryFailure.Connection)]
        [DataRow(DeliveryFailure.Timeout)]
        [DataRow(DeliveryFailure.Disposed)]
        public void StartMatch_GuestCallbackFails_HostStillGetsCreatedMatch(DeliveryFailure failure)
        {
            TestRoom.JoinGuest();
            TestRoom.GuestNotifications.MatchStartError = ErrorFor(failure);
            var service = new MatchService();

            MatchSession match = service.StartMatch(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            Assert.AreEqual((TestRoom.RoomId, TestRoom.Guest.Session.PlayerId, 1),
                (match.RoomId, match.GuestPlayerId, TestRoom.GuestNotifications.MatchStartAttempts));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void StartMatch_HostStarts_NotifiesGuestWithSameMatchIdentifier()
        {
            TestRoom.JoinGuest();
            var service = new MatchService();

            MatchSession match = service.StartMatch(TestRoom.Host.Session.SessionId, TestRoom.RoomId);

            Assert.AreSequenceEqual(new[] { (match.RoomId, match.MatchId) }, TestRoom.GuestNotifications.StartedMatches);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void JoinMatch_WhitespaceRoomIdentifier_ReturnsInvalidRequest()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            var service = new MatchService();

            string error = ServiceFaultCode.Read<MatchFault>(
                () => service.JoinMatch(TestRoom.Guest.Session.SessionId, " ", match.Session.MatchId),
                fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRequest, error);
        }

        public enum DeliveryFailure
        {
            Connection,
            Timeout,
            Disposed
        }

        private static Exception ErrorFor(DeliveryFailure failure)
        {
            switch (failure)
            {
                case DeliveryFailure.Connection:
                    return new CommunicationException("Callback disconnected.");
                case DeliveryFailure.Timeout:
                    return new TimeoutException("Callback did not respond.");
                case DeliveryFailure.Disposed:
                    return new ObjectDisposedException("Callback");
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }

        private static string ReadLobbyFault(Action operation)
        {
            return ServiceFaultCode.Read<LobbyFault>(operation, fault => fault.ErrorCode);
        }
    }
}
