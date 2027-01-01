using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers.Game;
using Backgammon.Client.GameReference;

namespace Backgammon.Client.Tests.Controllers.Game
{
    [TestClass]
    public class BoardSnapshotBoundaryTests
    {
        [TestMethod]
        [DataRow(1)]
        [DataRow(6)]
        [DataRow(12)]
        [DataRow(13)]
        [DataRow(19)]
        [DataRow(24)]
        public void CreateFromMatchBoard_ReorderedPoints_UsesPointNumber(int pointNumber)
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.Points[pointNumber - 1].Owner = CheckerColor.Blue;
            snapshot.Points[pointNumber - 1].Count = 3;
            Array.Reverse(snapshot.Points);

            BoardState board = BoardState.CreateFromMatchBoard(snapshot);
            BoardPoint point = board.GetPoint(pointNumber);

            Assert.AreEqual((CheckerColor.Blue, 3), (point.Owner, point.Count));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(11)]
        [DataRow(23)]
        public void CreateFromMatchBoard_NullPoint_RejectsSnapshot(int index)
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.Points[index] = null;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(25)]
        public void CreateFromMatchBoard_InvalidPointNumber_RejectsSnapshot(int pointNumber)
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.Points[0].Number = pointNumber;

            Assert.Throws<ArgumentOutOfRangeException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        [TestMethod]
        public void CreateFromMatchBoard_DuplicatePoint_RejectsSnapshot()
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.Points[23].Number = 1;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        [TestMethod]
        public void CreateFromMatchBoard_Counters_PreservesAllValues()
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.BlueOnBar = 2;
            snapshot.PinkOnBar = 3;
            snapshot.BlueBorneOff = 4;
            snapshot.PinkBorneOff = 5;

            BoardState board = BoardState.CreateFromMatchBoard(snapshot);

            Assert.AreEqual((2, 3, 4, 5),
                (board.BlueOnBar, board.PinkOnBar, board.BlueBorneOff, board.PinkBorneOff));
        }

        [TestMethod]
        public void CreateFromMatchBoard_ExtraPoint_RejectsSnapshot()
        {
            MatchBoardState snapshot = CreateSnapshot();
            var extraPoints = new MatchPointState[25];
            Array.Copy(snapshot.Points, extraPoints, snapshot.Points.Length);
            snapshot.Points = extraPoints;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        [TestMethod]
        public void CreateFromMatchBoard_NullPoints_RejectsSnapshot()
        {
            MatchBoardState snapshot = CreateSnapshot();
            snapshot.Points = null;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        private static MatchBoardState CreateSnapshot()
        {
            var snapshot = new MatchBoardState();
            snapshot.Points = new MatchPointState[24];
            for (int index = 0; index < snapshot.Points.Length; index++)
            {
                snapshot.Points[index] = new MatchPointState
                {
                    Number = index + 1,
                    Owner = CheckerColor.None,
                    Count = 0
                };
            }

            return snapshot;
        }
    }
}
