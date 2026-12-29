using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public sealed class MatchCompletionTests
    {
        private const int HostId = -1;
        private const int GuestId = -2;
        private const int OutsiderId = -3;

        [TestMethod]
        public void Complete_GuestWinsByBearingOff_RecordsGuestWin()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);

            bool completed = MatchCompletion.Complete(match, GuestId, MatchEndReason.AllCheckersBorneOff);

            MatchResult result = match.State.Result;
            Assert.AreEqual((true, MatchPhase.Finished, GuestId, HostId, MatchEndReason.AllCheckersBorneOff),
                (completed, match.State.Phase, result.WinnerPlayerId, result.LoserPlayerId, result.Reason));
        }

        [TestMethod]
        public void Complete_HostWinsByTimeout_RecordsWinnerAndLoser()
        {
            ActiveMatch match = CreateMatch(MatchPhase.WaitingForRoll);

            MatchCompletion.Complete(match, HostId, MatchEndReason.TimeExpired);

            MatchResult result = match.State.Result;
            Assert.AreEqual((HostId, GuestId, MatchEndReason.TimeExpired),
                (result.WinnerPlayerId, result.LoserPlayerId, result.Reason));
        }

        [TestMethod]
        public void Complete_TurnClockRunning_StopsTurnClock()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);
            match.Clock.StartTurn(isHostTurn: true);

            MatchCompletion.Complete(match, HostId, MatchEndReason.AllCheckersBorneOff);

            Assert.AreEqual((false, TimeSpan.Zero),
                (match.State.Clock.IsRunning, match.State.Clock.GraceRemainingTime));
        }

        [TestMethod]
        public void Complete_TurnHasMovesAndHistory_ClearsTurnActions()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);
            MatchTurnState turn = match.State.Turn;
            turn.CanUndo = true;
            turn.CanConfirm = true;
            turn.AvailableMoves = new[]
            {
                new CheckerMove { SourcePointNumber = 24, DestinationPointNumber = 23, FirstDieUses = 1 }
            };
            match.TurnHistory.Save(MatchStateFactory.CreateTurnSnapshot(match.State));

            MatchCompletion.Complete(match, HostId, MatchEndReason.TimeExpired);

            Assert.AreEqual((false, false, 0, false),
                (turn.CanUndo, turn.CanConfirm, turn.AvailableMoves.Length, match.TurnHistory.HasSnapshots));
        }

        [TestMethod]
        public void Complete_GuestWins_LeavesNoPendingResultOrAward()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);

            MatchCompletion.Complete(match, GuestId, MatchEndReason.AllCheckersBorneOff);

            MatchResult result = match.State.Result;
            Assert.AreEqual(((CompletedMatch)null, false, false, 0),
                (match.PendingCompletedMatch, result.IsSavePending, result.PointsCredited, result.PointsAwarded));
        }

        [TestMethod]
        public void Complete_AlreadyFinished_PreservesRecordedResult()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);
            MatchCompletion.Complete(match, HostId, MatchEndReason.AllCheckersBorneOff);

            bool completedAgain = MatchCompletion.Complete(match, GuestId, MatchEndReason.TimeExpired);

            MatchResult result = match.State.Result;
            Assert.AreEqual((false, HostId, MatchEndReason.AllCheckersBorneOff),
                (completedAgain, result.WinnerPlayerId, result.Reason));
        }

        [TestMethod]
        public void Complete_MatchStillInPreparation_ThrowsArgumentException()
        {
            ActiveMatch match = CreateMatch(MatchPhase.WaitingForPlayers);

            Assert.Throws<ArgumentException>(() => MatchCompletion.Complete(match, HostId, MatchEndReason.TimeExpired));
        }

        [TestMethod]
        public void Complete_WinnerOutsideMatch_ThrowsArgumentException()
        {
            ActiveMatch match = CreateMatch(MatchPhase.WaitingForRoll);

            Assert.Throws<ArgumentException>(() =>
                MatchCompletion.Complete(match, OutsiderId, MatchEndReason.TimeExpired));
        }

        [TestMethod]
        public void Complete_UnspecifiedEndReason_ThrowsArgumentOutOfRangeException()
        {
            ActiveMatch match = CreateMatch(MatchPhase.MovingCheckers);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                MatchCompletion.Complete(match, HostId, MatchEndReason.None));
        }

        [TestMethod]
        public void Complete_GuestWinsAgainstRegisteredOpponent_DoesNotCreditPoints()
        {
            var session = new MatchSession
            {
                MatchId = Guid.NewGuid().ToString(),
                RoomId = "ABC123",
                HostPlayerId = 42,
                GuestPlayerId = GuestId
            };
            var match = new ActiveMatch(session);
            match.State.Phase = MatchPhase.WaitingForRoll;

            MatchCompletion.Complete(match, GuestId, MatchEndReason.TimeExpired);

            MatchResult result = match.State.Result;
            Assert.AreEqual((GuestId, 42, false, false),
                (result.WinnerPlayerId, result.LoserPlayerId, result.PointsCredited, result.IsSavePending));
        }

        private static ActiveMatch CreateMatch(MatchPhase phase)
        {
            var session = new MatchSession
            {
                MatchId = Guid.NewGuid().ToString(),
                RoomId = "ABC123",
                HostPlayerId = HostId,
                GuestPlayerId = GuestId
            };

            var match = new ActiveMatch(session);
            match.State.Phase = phase;
            return match;
        }
    }
}
