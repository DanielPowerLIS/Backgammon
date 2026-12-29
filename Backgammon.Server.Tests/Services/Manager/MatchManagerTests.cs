using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Manager
{
    [TestClass]
    public sealed class MatchManagerTests : LobbyTestBase
    {
        [TestMethod]
        public void FindActiveMatch_ForFinishedMatch_ReturnsNull()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            match.State.Phase = MatchPhase.WaitingForRoll;
            MatchCompletion.Complete(match, match.Session.HostPlayerId, MatchEndReason.TimeExpired);

            MatchSession result = MatchManager.FindActiveMatch(match.Session.HostPlayerId);

            Assert.IsNull(result);
        }

        [TestMethod]
        public void JoinMatch_EditingReturnedSession_DoesNotChangeRegisteredParticipants()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            MatchSession session = match.Session;
            MatchSession copy = MatchManager.JoinMatch(session.HostPlayerId, session.RoomId, session.MatchId);
            copy.GuestPlayerId = 0;

            MatchSession read = MatchManager.JoinMatch(session.GuestPlayerId, session.RoomId, session.MatchId);

            Assert.AreEqual(TestRoom.Guest.Session.PlayerId, read.GuestPlayerId);
        }

        [TestMethod]
        public void CreateMatch_WhenSamePlayersHaveActiveMatch_ReusesIt()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));

            MatchSession reused = MatchManager.CreateMatch(match.Session.HostPlayerId, match.Session.RoomId);

            Assert.AreEqual(match.Session.MatchId, reused.MatchId);
        }

        [TestMethod]
        public void RemoveMatch_ExistingRoom_RemovesRegisteredMatch()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            MatchSession session = match.Session;
            MatchManager.RemoveMatch(session.RoomId);

            Assert.Throws<KeyNotFoundException>(() => MatchManager.JoinMatch(session.HostPlayerId, session.RoomId, session.MatchId));
        }

        [TestMethod]
        public void GetUnavailableMatchErrorCode_OutsideExpiredMatch_ReturnsGeneralMatchUnavailable()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            MatchSession session = match.Session;
            int outsiderId = TestRoom.CreatePlayer().Session.PlayerId;
            LobbyManager.CloseRoomIfPreparationExpired(match);

            string code = MatchManager.GetUnavailableMatchErrorCode(outsiderId, session.RoomId, session.MatchId);

            Assert.AreEqual(ErrorCodes.MatchUnavailable, code);
        }

        [TestMethod]
        public void CancelPreparationIfExpired_BeforeDeadline_ReturnsFalse()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));

            bool canceled = MatchManager.CancelPreparationIfExpired(match);

            Assert.IsFalse(canceled);
        }

        [TestMethod]
        public void GetUnavailableMatchErrorCode_ParticipantOfExpiredMatch_ReturnsPreparationTimedOut()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            int participantId = TestRoom.Guest.Session.PlayerId;
            string roomId = match.Session.RoomId;
            string matchId = match.Session.MatchId;
            LobbyManager.CloseRoomIfPreparationExpired(match);

            string errorCode = MatchManager.GetUnavailableMatchErrorCode(participantId, roomId, matchId);

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, errorCode);
        }

        [TestMethod]
        public void FindActiveMatch_PlayerHasActiveMatch_ReturnsMatchingSession()
        {
            TestRoom.JoinGuest();
            MatchSession started = MatchManager.CreateMatch(TestRoom.Host.Session.PlayerId, TestRoom.RoomId);

            MatchSession found = MatchManager.FindActiveMatch(TestRoom.Guest.Session.PlayerId);

            Assert.AreEqual(started.MatchId, found?.MatchId);
        }

        [TestMethod]
        public void FindActiveMatch_PlayerOutsideActiveMatch_ReturnsNull()
        {
            TestRoom.JoinGuest();
            MatchManager.CreateMatch(TestRoom.Host.Session.PlayerId, TestRoom.RoomId);
            int outsiderId = TestRoom.CreatePlayer().Session.PlayerId;

            MatchSession found = MatchManager.FindActiveMatch(outsiderId);

            Assert.IsNull(found);
        }

        [TestMethod]
        public void FindActiveMatch_PreparationExpired_ReturnsNull()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            LobbyManager.CloseRoomIfPreparationExpired(match);

            MatchSession found = MatchManager.FindActiveMatch(TestRoom.Guest.Session.PlayerId);

            Assert.IsNull(found);
        }
    }
}
