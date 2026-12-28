using System;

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
        // CP-007.
        [TestMethod]
        public void CancelPreparationIfExpired_BeforeDeadline_ReturnsFalse()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));

            bool canceled = MatchManager.CancelPreparationIfExpired(match);

            Assert.IsFalse(canceled);
        }

        // CP-010.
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

        // CP-038.
        [TestMethod]
        public void FindActiveMatch_PlayerHasActiveMatch_ReturnsMatchingSession()
        {
            TestRoom.JoinGuest();
            MatchSession started = MatchManager.CreateMatch(TestRoom.Host.Session.PlayerId, TestRoom.RoomId);

            MatchSession found = MatchManager.FindActiveMatch(TestRoom.Guest.Session.PlayerId);

            Assert.AreEqual(started.MatchId, found?.MatchId);
        }

        // CP-039.
        [TestMethod]
        public void FindActiveMatch_PlayerOutsideActiveMatch_ReturnsNull()
        {
            TestRoom.JoinGuest();
            MatchManager.CreateMatch(TestRoom.Host.Session.PlayerId, TestRoom.RoomId);
            int outsiderId = TestRoom.CreatePlayer().Session.PlayerId;

            MatchSession found = MatchManager.FindActiveMatch(outsiderId);

            Assert.IsNull(found);
        }

        // CP-040.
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
