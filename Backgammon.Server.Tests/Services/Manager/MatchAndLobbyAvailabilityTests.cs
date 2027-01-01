using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Lobby;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class MatchAndLobbyAvailabilityTests : LobbyTestBase
    {
        [TestMethod]
        [TestCategory("Alternate")]
        public void CloseRoomIfPreparationExpired_DeadlineNotReached_LeavesLobbyAndMatchAvailable()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));

            LobbyManager.CloseRoomIfPreparationExpired(match);

            MatchSession active = MatchManager.FindActiveMatch(match.Session.HostPlayerId);
            Assert.AreEqual((match.Session.MatchId, 0, 0),
                (active?.MatchId, TestRoom.HostNotifications.CloseReasons.Count, TestRoom.GuestNotifications.CloseReasons.Count));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(MatchPhase.StartingCountdown)]
        [DataRow(MatchPhase.WaitingForRoll)]
        public void CloseRoomIfPreparationExpired_AlreadyInCountdownOrPlaying_DoesNotCloseRoom(MatchPhase phase)
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            match.Preparation.Phase = phase;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual((TestRoom.RoomId, 0),
                (LobbyManager.FindSavedLobbySession(TestRoom.RoomId).RoomData.RoomId, TestRoom.HostNotifications.CloseReasons.Count));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CancelPreparationIfExpired_MatchAlreadyRemoved_ReturnsFalse()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            MatchManager.RemoveMatch(match.Session.RoomId);

            Assert.IsFalse(MatchManager.CancelPreparationIfExpired(match));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CloseRoomIfPreparationExpired_TimerFromPreviousMatch_PreservesReplacement()
        {
            ActiveMatch oldMatch = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            oldMatch.State.Phase = MatchPhase.Finished;
            MatchSession replacement = MatchManager.CreateMatch(oldMatch.Session.HostPlayerId, oldMatch.Session.RoomId);

            LobbyManager.CloseRoomIfPreparationExpired(oldMatch);

            MatchSession active = MatchManager.FindActiveMatch(replacement.HostPlayerId);
            Assert.AreEqual((replacement.MatchId, 0),
                (active?.MatchId, TestRoom.HostNotifications.CloseReasons.Count));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CompleteCountdown_TickForReplacedMatch_RejectsOldInstance()
        {
            ActiveMatch oldMatch = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            oldMatch.State.Phase = MatchPhase.Finished;
            MatchManager.CreateMatch(oldMatch.Session.HostPlayerId, oldMatch.Session.RoomId);

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.CompleteCountdown(oldMatch));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetGuestCallback_MatchIdentifierIsStale_RejectsOldRequest()
        {
            ActiveMatch oldMatch = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            oldMatch.State.Phase = MatchPhase.Finished;
            MatchManager.CreateMatch(oldMatch.Session.HostPlayerId, oldMatch.Session.RoomId);

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.GetGuestCallback(oldMatch.Session));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void StartMatch_OldMatchHasDifferentGuest_ReportsUnavailable()
        {
            ActiveMatch original = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            LobbySession room = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            LobbyManager.CancelJoin(room, original.Session.GuestPlayerId);
            LobbyPlayer replacement = TestRoom.CreatePlayer();
            LobbyManager.JoinRoom(replacement, TestRoom.RoomId, new LobbyCloseRecorder());
            var service = new MatchService();

            string error = ServiceFaultCode.Read<MatchFault>(
                () => service.StartMatch(TestRoom.Host.Session.SessionId, TestRoom.RoomId), fault => fault.ErrorCode);

            Assert.AreEqual(ErrorCodes.MatchUnavailable, error);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetGuestCallback_GuestCallbackAlreadyCleared_RejectsDelivery()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            LobbySession room = LobbyManager.FindSavedLobbySession(match.Session.RoomId);
            room.GuestCallback = null;

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.GetGuestCallback(match.Session));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetGameCallbacks_WrongMatchIdentifier_RejectsStaleRequest()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            var player = new MatchPlayer(match.Session.HostPlayerId, match.Session.RoomId, Guid.NewGuid().ToString());

            Assert.ThrowsExactly<KeyNotFoundException>(() => MatchManager.GetGameCallbacks(player));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void GetGameCallbacks_PlayerOutsideMatch_RejectsAccess()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            int outsider = TestRoom.CreatePlayer().Session.PlayerId;
            var player = new MatchPlayer(outsider, match.Session.RoomId, match.Session.MatchId);

            Assert.ThrowsExactly<UnauthorizedAccessException>(() => MatchManager.GetGameCallbacks(player));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void LeaveRoomAsGuest_HostRequestsGuestDeparture_RejectsAccess()
        {
            TestRoom.JoinGuest();

            Assert.ThrowsExactly<UnauthorizedAccessException>(
                () => LobbyManager.LeaveRoomAsGuest(TestRoom.Host.Session, TestRoom.RoomId));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void LeaveRoomAsGuest_UnrelatedPlayerRequestsDeparture_RejectsAccess()
        {
            TestRoom.JoinGuest();
            var outsider = TestRoom.CreatePlayer();

            Assert.ThrowsExactly<UnauthorizedAccessException>(
                () => LobbyManager.LeaveRoomAsGuest(outsider.Session, TestRoom.RoomId));
        }

        [TestMethod]
        public void Preparation_WaitingBeforeDeadline_KeepsRoomOpen()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(5));

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual(TestRoom.RoomId,
                LobbyManager.FindSavedLobbySession(TestRoom.RoomId).RoomData.RoomId);
        }

        [TestMethod]
        public void Preparation_WaitingPastDeadline_RemovesMatch()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.IsNull(MatchManager.FindActiveMatch(match.Session.HostPlayerId));
        }

        [TestMethod]
        public void Preparation_OpeningRollBeforeDeadline_KeepsRoomOpen()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(5));
            match.Preparation.Phase = MatchPhase.OpeningRoll;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual(TestRoom.RoomId,
                LobbyManager.FindSavedLobbySession(TestRoom.RoomId).RoomData.RoomId);
        }

        [TestMethod]
        public void Preparation_OpeningRollPastDeadline_ClosesRoom()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            match.Preparation.Phase = MatchPhase.OpeningRoll;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.Throws<KeyNotFoundException>(() =>
                LobbyManager.FindSavedLobbySession(TestRoom.RoomId));
        }

        [TestMethod]
        public void Preparation_TurnAlreadyStarted_ExpiredDeadlineDoesNotCancelMatch()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            match.Preparation.Phase = MatchPhase.WaitingForRoll;
            match.State.Phase = MatchPhase.WaitingForRoll;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual(match.Session.MatchId,
                MatchManager.FindActiveMatch(match.Session.HostPlayerId).MatchId);
        }

        [TestMethod]
        public void Preparation_CountdownStarted_ExpiredWaitingTimerDoesNotCloseRoom()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            match.Preparation.Phase = MatchPhase.StartingCountdown;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual(TestRoom.RoomId,
                LobbyManager.FindSavedLobbySession(TestRoom.RoomId).RoomData.RoomId);
        }

        [TestMethod]
        public void Preparation_ReplacedMatch_ExpiredPreviousTimerKeepsNewMatch()
        {
            ActiveMatch oldMatch = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            oldMatch.State.Phase = MatchPhase.Finished;
            MatchSession replacement = MatchManager.CreateMatch(
                oldMatch.Session.HostPlayerId, oldMatch.Session.RoomId);

            LobbyManager.CloseRoomIfPreparationExpired(oldMatch);

            Assert.AreEqual(replacement.MatchId,
                MatchManager.FindActiveMatch(replacement.HostPlayerId).MatchId);
        }

        [TestMethod]
        public void Preparation_HostCallbackMissing_GuestStillReceivesClosure()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            LobbySession room = LobbyManager.FindSavedLobbySession(TestRoom.RoomId);
            room.HostCallback = null;

            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreSequenceEqual(
                new[] { LobbyCloseReason.PreparationTimedOut },
                TestRoom.GuestNotifications.CloseReasons);
        }

        [TestMethod]
        public void Preparation_RepeatedExpiration_SendsOneClosurePerPlayer()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));

            LobbyManager.CloseRoomIfPreparationExpired(match);
            LobbyManager.CloseRoomIfPreparationExpired(match);

            Assert.AreEqual((1, 1),
                (TestRoom.HostNotifications.CloseReasons.Count,
                    TestRoom.GuestNotifications.CloseReasons.Count));
        }

        [TestMethod]
        public void Preparation_CancelledMatch_ReportsTimeoutToParticipant()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            LobbyManager.CloseRoomIfPreparationExpired(match);

            string errorCode = MatchManager.GetUnavailableMatchErrorCode(
                match.Session.HostPlayerId, match.Session.RoomId, match.Session.MatchId);

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, errorCode);
        }
    }
}
