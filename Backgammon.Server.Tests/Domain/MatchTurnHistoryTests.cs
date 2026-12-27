using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchTurnHistoryTests
    {
        [TestMethod]
        public void HasSnapshots_Empty_ReturnsFalse()
        {
            var history = new MatchTurnHistory();

            bool hasSnapshots = history.HasSnapshots;

            Assert.IsFalse(hasSnapshots);
        }

        [TestMethod]
        public void Save_Valid_HasSnapshots()
        {
            var history = new MatchTurnHistory();
            TurnSnapshot snapshot = CreateSnapshot(10);

            history.Save(snapshot);

            Assert.IsTrue(history.HasSnapshots);
        }

        [TestMethod]
        public void Save_Null_ThrowsArgumentNull()
        {
            var history = new MatchTurnHistory();

            Assert.Throws<ArgumentNullException>(() => history.Save(null));
        }

        [TestMethod]
        public void GetLastSnapshot_Empty_ThrowsInvalidOperation()
        {
            var history = new MatchTurnHistory();

            Assert.Throws<InvalidOperationException>(
                () => history.GetLastSnapshot());
        }

        [TestMethod]
        public void TakeLastSnapshot_Empty_ThrowsInvalidOperation()
        {
            var history = new MatchTurnHistory();

            Assert.Throws<InvalidOperationException>(
                () => history.TakeLastSnapshot());
        }

        [TestMethod]
        public void GetLastSnapshot_TwoSaved_ReturnsLast()
        {
            var history = new MatchTurnHistory();
            TurnSnapshot first = CreateSnapshot(10);
            TurnSnapshot last = CreateSnapshot(20);
            history.Save(first);
            history.Save(last);

            TurnSnapshot result = history.GetLastSnapshot();

            Assert.AreSame(last, result);
        }

        [TestMethod]
        public void GetLastSnapshot_OneSaved_KeepsHistory()
        {
            var history = new MatchTurnHistory();
            history.Save(CreateSnapshot(10));

            history.GetLastSnapshot();

            Assert.IsTrue(history.HasSnapshots);
        }

        [TestMethod]
        public void TakeLastSnapshot_TwoSaved_ReturnsLast()
        {
            var history = new MatchTurnHistory();
            TurnSnapshot first = CreateSnapshot(10);
            TurnSnapshot last = CreateSnapshot(20);
            history.Save(first);
            history.Save(last);

            TurnSnapshot result = history.TakeLastSnapshot();

            Assert.AreSame(last, result);
        }

        [TestMethod]
        public void TakeLastSnapshot_TwoSaved_RevealsPrevious()
        {
            var history = new MatchTurnHistory();
            TurnSnapshot first = CreateSnapshot(10);
            history.Save(first);
            history.Save(CreateSnapshot(20));

            history.TakeLastSnapshot();
            TurnSnapshot result = history.GetLastSnapshot();

            Assert.AreSame(first, result);
        }

        [TestMethod]
        public void Clear_Saved_EmptiesHistory()
        {
            var history = new MatchTurnHistory();
            history.Save(CreateSnapshot(10));
            history.Save(CreateSnapshot(20));

            history.Clear();

            Assert.IsFalse(history.HasSnapshots);
        }

        private static TurnSnapshot CreateSnapshot(int sharedPot)
        {
            var board = new MatchBoardState();
            var dice = new MatchDiceState();
            var snapshot = new TurnSnapshot(board, dice, sharedPot);

            return snapshot;
        }
    }
}
