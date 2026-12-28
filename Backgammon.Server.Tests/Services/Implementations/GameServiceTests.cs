using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;
using Backgammon.Server.Services.Implementations;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;

namespace Backgammon.Server.Tests.Services.Implementations
{
    [TestClass]
    public sealed class GameServiceTests : LobbyTestBase
    {
        private readonly GameService _service = new GameService();

        // CP-121.
        [TestMethod]
        public void GetMatchState_UnknownSession_ReturnsSessionExpired()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            string sessionId = Guid.NewGuid().ToString();
            string roomId = match.Session.RoomId;
            string matchId = match.Session.MatchId;

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.GetMatchState(sessionId, roomId, matchId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.SessionExpired, code);
        }

        // CP-122.
        [TestMethod]
        public void GetMatchState_MissingMatchId_ReturnsInvalidRequest()
        {
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.GetMatchState(sessionId, roomId, string.Empty),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidRequest, code);
        }

        // CP-123.
        [TestMethod]
        public void GetMatchState_PlayerOutsideMatch_ReturnsAccessDenied()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            string sessionId = TestRoom.CreatePlayer().Session.SessionId;
            string roomId = match.Session.RoomId;
            string matchId = match.Session.MatchId;

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.GetMatchState(sessionId, roomId, matchId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        // CP-124.
        [TestMethod]
        public void GetMatchState_FinishedMatch_ReturnsRecordedWinnerAndReason()
        {
            ActiveMatch match = CreateMatchWithHostTurn();
            int winnerId = match.Session.GuestPlayerId;
            MatchCompletion.Complete(match, winnerId, MatchEndReason.TimeExpired);

            MatchState state = _service.GetMatchState(
                TestRoom.Host.Session.SessionId, match.Session.RoomId, match.Session.MatchId);

            Assert.AreEqual((MatchPhase.Finished, winnerId, MatchEndReason.TimeExpired),
                (state.Phase, state.Result.WinnerPlayerId, state.Result.Reason));
        }

        // CP-125.
        [TestMethod]
        public void GetMatchPreparation_ExpiredPreparation_ReturnsPreparationTimedOut()
        {
            MatchSession match = ExpirePreparation();
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = match.RoomId;
            string matchId = match.MatchId;

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.GetMatchPreparation(sessionId, roomId, matchId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, code);
        }

        // CP-126.
        [TestMethod]
        public void GetMatchPreparation_UnknownMatchId_ReturnsMatchUnavailable()
        {
            TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            string sessionId = TestRoom.Host.Session.SessionId;
            string roomId = TestRoom.RoomId;
            string wrongMatchId = Guid.NewGuid().ToString();

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.GetMatchPreparation(sessionId, roomId, wrongMatchId),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.MatchUnavailable, code);
        }

        // CP-127.
        [TestMethod]
        public void RollOpeningDie_ExpiredPreparation_ReturnsPreparationTimedOut()
        {
            MatchSession match = ExpirePreparation();
            string sessionId = TestRoom.Guest.Session.SessionId;
            var roll = new PlayerOpeningRoll { RoomId = match.RoomId, MatchId = match.MatchId, RoundNumber = 1 };

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.RollOpeningDie(sessionId, roll),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.PreparationTimedOut, code);
        }

        // CP-128.
        [TestMethod]
        public void RollDice_OutdatedVersion_ReturnsInvalidInput()
        {
            ActiveMatch match = CreateMatchWithHostTurn();
            string sessionId = TestRoom.Host.Session.SessionId;
            PlayerTurn turn = CreateTurnRequest(match);
            turn.ExpectedVersion--;

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.RollDice(sessionId, turn),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-129.
        [TestMethod]
        public void MoveChecker_MissingMove_ReturnsInvalidInput()
        {
            ActiveMatch match = CreateMatchWithHostTurn();
            match.State.Phase = MatchPhase.MovingCheckers;
            string sessionId = TestRoom.Host.Session.SessionId;
            var request = new PlayerCheckerMove
            {
                RoomId = match.Session.RoomId,
                MatchId = match.Session.MatchId,
                ExpectedVersion = match.State.Version,
                Move = null
            };

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.MoveChecker(sessionId, request),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.InvalidInput, code);
        }

        // CP-130.
        [TestMethod]
        public void ConfirmTurn_RequestFromOtherPlayer_ReturnsAccessDenied()
        {
            ActiveMatch match = CreateMatchWithHostTurn();
            match.State.Phase = MatchPhase.MovingCheckers;
            string sessionId = TestRoom.Guest.Session.SessionId;
            PlayerTurn turn = CreateTurnRequest(match);

            string code = ServiceFaultCode.Read<MatchFault>(
                () => _service.ConfirmTurn(sessionId, turn),
                detail => detail.ErrorCode);

            Assert.AreEqual(ErrorCodes.AccessDenied, code);
        }

        private ActiveMatch CreateMatchWithHostTurn()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddMinutes(1));
            match.State.Phase = MatchPhase.WaitingForRoll;
            match.State.Turn.CurrentPlayerId = match.Session.HostPlayerId;
            return match;
        }

        private MatchSession ExpirePreparation()
        {
            ActiveMatch match = TestRoom.CreatePreparation(DateTime.UtcNow.AddSeconds(-1));
            LobbyManager.CloseRoomIfPreparationExpired(match);
            return match.Session;
        }

        private static PlayerTurn CreateTurnRequest(ActiveMatch match)
        {
            return new PlayerTurn
            {
                RoomId = match.Session.RoomId,
                MatchId = match.Session.MatchId,
                ExpectedVersion = match.State.Version
            };
        }
    }
}
