using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchStateFactoryTests
    {
        [TestMethod]
        public void Copy_BoardChanged_KeepsOriginal()
        {
            MatchState state = CreateState();

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Board.Points[7].Count = 0;

            Assert.AreEqual(1, state.Board.Points[7].Count);
        }

        [TestMethod]
        public void Copy_DiceChanged_KeepsOriginal()
        {
            MatchState state = CreateState();

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Turn.Dice.FirstDieRemainingUses = 0;

            Assert.AreEqual(1, state.Turn.Dice.FirstDieRemainingUses);
        }

        [TestMethod]
        public void Copy_MoveChanged_KeepsOriginal()
        {
            MatchState state = CreateState();

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Turn.AvailableMoves[0].DestinationPointNumber = 5;

            Assert.AreEqual(6, state.Turn.AvailableMoves[0].DestinationPointNumber);
        }

        [TestMethod]
        public void Copy_ClockChanged_KeepsOriginal()
        {
            MatchState state = CreateState();

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Clock.HostRemainingTime = TimeSpan.Zero;

            Assert.AreEqual(TimeSpan.FromSeconds(90), state.Clock.HostRemainingTime);
        }

        [TestMethod]
        public void Copy_ResultChanged_KeepsOriginal()
        {
            MatchState state = CreateState();

            MatchState copy = MatchStateFactory.Copy(state);
            copy.Result.WinnerPlayerId = 8;

            Assert.AreEqual(7, state.Result.WinnerPlayerId);
        }

        [TestMethod]
        public void CreateTurnSnapshot_BoardChanged_KeepsSnapshot()
        {
            MatchState state = CreateState();

            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            state.Board.Points[7].Count = 0;

            Assert.AreEqual(1, snapshot.Board.Points[7].Count);
        }

        [TestMethod]
        public void CreateTurnSnapshot_DiceChanged_KeepsSnapshot()
        {
            MatchState state = CreateState();

            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            state.Turn.Dice.FirstDieRemainingUses = 0;

            Assert.AreEqual(1, snapshot.Dice.FirstDieRemainingUses);
        }

        [TestMethod]
        public void RestoreTurnSnapshot_BoardChanged_RestoresBoard()
        {
            MatchState state = CreateState();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            state.Board.Points[7].Count = 0;

            MatchStateFactory.RestoreTurnSnapshot(state, snapshot);

            Assert.AreEqual(1, state.Board.Points[7].Count);
        }

        [TestMethod]
        public void RestoreTurnSnapshot_DiceSpent_RestoresDie()
        {
            MatchState state = CreateState();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            state.Turn.Dice.FirstDieRemainingUses = 0;

            MatchStateFactory.RestoreTurnSnapshot(state, snapshot);

            Assert.AreEqual(1, state.Turn.Dice.FirstDieRemainingUses);
        }

        [TestMethod]
        public void RestoreTurnSnapshot_PotChanged_RestoresPot()
        {
            MatchState state = CreateState();
            TurnSnapshot snapshot = MatchStateFactory.CreateTurnSnapshot(state);
            state.SharedPot = 100;

            MatchStateFactory.RestoreTurnSnapshot(state, snapshot);

            Assert.AreEqual(30, state.SharedPot);
        }

        private static MatchState CreateState()
        {
            var state = new MatchState
            {
                SharedPot = 30
            };

            state.Board.Points[7].Owner = CheckerColor.Blue;
            state.Board.Points[7].Count = 1;
            state.Turn.Dice.FirstDieValue = 2;
            state.Turn.Dice.FirstDieRemainingUses = 1;
            state.Turn.AvailableMoves = new[]
            {
                new CheckerMove
                {
                    SourcePointNumber = 8,
                    DestinationPointNumber = 6,
                    FirstDieUses = 1
                }
            };
            state.Clock.HostRemainingTime = TimeSpan.FromSeconds(90);
            state.Result.WinnerPlayerId = 7;

            return state;
        }
    }
}
