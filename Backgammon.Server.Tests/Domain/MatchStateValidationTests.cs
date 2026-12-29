using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public sealed class MatchStateValidationTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public void CreateInitial_CurrentSession_PreservesIdentifiersAndBuildsStartingPosition()
        {
            var session = new MatchSession { MatchId = "match-1", RoomId = "ABC123" };

            MatchState state = MatchStateFactory.CreateInitial(session);

            Assert.AreEqual(("match-1", "ABC123", MatchPhase.WaitingForPlayers, 1L, 24),
                (state.MatchId, state.RoomId, state.Phase, state.Version, state.Board.Points.Length));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CreateInitial_NoMatchSession_RejectsRequest()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchStateFactory.CreateInitial(null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(MissingPart.State, "matchState")]
        [DataRow(MissingPart.Board, "boardState")]
        [DataRow(MissingPart.Dice, "diceState")]
        [DataRow(MissingPart.Moves, "availableMoves")]
        [DataRow(MissingPart.Turn, "turnState")]
        [DataRow(MissingPart.Clock, "clockState")]
        [DataRow(MissingPart.Result, "matchResult")]
        public void Copy_MissingComponent_ReportsWhichPartOfMatchStateIsMissing(MissingPart part, string expectedParameter)
        {
            MatchState state = RemovePart(part);
            string actualParameter = null;

            try
            {
                MatchStateFactory.Copy(state);
            }
            catch (ArgumentNullException error)
            {
                actualParameter = error.ParamName;
            }

            Assert.AreEqual(expectedParameter, actualParameter);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Copy_NullEntryInMoves_RejectsIncompleteTurn()
        {
            var state = new MatchState();
            state.Turn.AvailableMoves = new[] { new CheckerMove(), null };

            Assert.ThrowsExactly<ArgumentException>(() => MatchStateFactory.Copy(state));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CreateTurnSnapshot_NullState_RejectsSnapshot()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => MatchStateFactory.CreateTurnSnapshot(null));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CreateTurnSnapshot_WithoutTurn_RejectsSnapshot()
        {
            var state = new MatchState { Turn = null };

            Assert.ThrowsExactly<ArgumentException>(() => MatchStateFactory.CreateTurnSnapshot(state));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(true)]
        [DataRow(false)]
        public void RestoreTurnSnapshot_NullStateOrSnapshot_RejectsRestore(bool missingState)
        {
            MatchState state = missingState ? null : new MatchState();
            TurnSnapshot snapshot = missingState ? MatchStateFactory.CreateTurnSnapshot(new MatchState()) : null;

            Assert.ThrowsExactly<ArgumentNullException>(() => MatchStateFactory.RestoreTurnSnapshot(state, snapshot));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void RestoreTurnSnapshot_WithoutCurrentTurn_RejectsRestore()
        {
            var state = new MatchState { Turn = null };
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(new MatchState());

            Assert.ThrowsExactly<ArgumentException>(() => MatchStateFactory.RestoreTurnSnapshot(state, snapshot));
        }

        public enum MissingPart
        {
            State,
            Board,
            Dice,
            Moves,
            Turn,
            Clock,
            Result
        }

        private static MatchState RemovePart(MissingPart part)
        {
            var state = new MatchState();
            switch (part)
            {
                case MissingPart.State:
                    return null;
                case MissingPart.Board:
                    state.Board = null;
                    break;
                case MissingPart.Dice:
                    state.Turn.Dice = null;
                    break;
                case MissingPart.Moves:
                    state.Turn.AvailableMoves = null;
                    break;
                case MissingPart.Turn:
                    state.Turn = null;
                    break;
                case MissingPart.Clock:
                    state.Clock = null;
                    break;
                case MissingPart.Result:
                    state.Result = null;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(part));
            }

            return state;
        }
    }
}
