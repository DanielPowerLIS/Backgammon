using System;
using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers.Game;
using Backgammon.Client.GameReference;

namespace Backgammon.Client.Tests.Controllers.Game
{
    [TestClass]
    public sealed class BoardStateTests
    {
        private const int FirstPointNumber = 1;
        private const int PointCount = 24;

        // CP-091.
        [TestMethod]
        public void CreateInitial_BlueCheckers_OccupyStartingPoints()
        {
            var expected = new[] { (6, 5), (8, 3), (13, 5), (24, 2) };

            BoardState board = BoardState.CreateInitial();

            CollectionAssert.AreEqual(expected, GetPlacements(board, CheckerColor.Blue));
        }

        // CP-092.
        [TestMethod]
        public void CreateInitial_PinkCheckers_OccupyStartingPoints()
        {
            var expected = new[] { (1, 2), (12, 5), (17, 3), (19, 5) };

            BoardState board = BoardState.CreateInitial();

            CollectionAssert.AreEqual(expected, GetPlacements(board, CheckerColor.Pink));
        }

        // CP-093.
        [TestMethod]
        public void Constructor_NewBoard_InitializesEachPointAsEmpty()
        {
            var expected = new (int Number, CheckerColor Owner, int Count)[PointCount];
            var actual = new (int Number, CheckerColor Owner, int Count)[PointCount];
            for (int index = 0; index < PointCount; index++)
            {
                expected[index] = (index + FirstPointNumber, CheckerColor.None, 0);
            }

            var board = new BoardState();

            for (int index = 0; index < PointCount; index++)
            {
                BoardPoint point = board.GetPoint(index + FirstPointNumber);
                actual[index] = (point.Number, point.Owner, point.Count);
            }

            CollectionAssert.AreEqual(expected, actual);
        }

        // CP-094.
        [TestMethod]
        public void GetPoint_BelowFirstPoint_ThrowsArgumentOutOfRangeException()
        {
            var board = new BoardState();
            int invalidPoint = FirstPointNumber - 1;

            Assert.Throws<ArgumentOutOfRangeException>(() => board.GetPoint(invalidPoint));
        }

        // CP-095.
        [TestMethod]
        public void GetPoint_AboveLastPoint_ThrowsArgumentOutOfRangeException()
        {
            var board = new BoardState();
            int invalidPoint = PointCount + 1;

            Assert.Throws<ArgumentOutOfRangeException>(() => board.GetPoint(invalidPoint));
        }

        // CP-096.
        [TestMethod]
        public void CreateFromMatchBoard_ReorderedSnapshot_MapsCheckersByPointNumber()
        {
            const int occupiedPoint = 7;
            const int checkerCount = 3;
            MatchBoardState snapshot = CreateEmptySnapshot();
            snapshot.Points[occupiedPoint - FirstPointNumber].Owner = CheckerColor.Pink;
            snapshot.Points[occupiedPoint - FirstPointNumber].Count = checkerCount;
            Array.Reverse(snapshot.Points);

            BoardState board = BoardState.CreateFromMatchBoard(snapshot);

            CollectionAssert.AreEqual(new[] { (occupiedPoint, checkerCount) }, GetPlacements(board, CheckerColor.Pink));
        }

        // CP-097.
        [TestMethod]
        public void CreateFromMatchBoard_SnapshotHasCapturedAndBorneOffCheckers_CopiesCounters()
        {
            MatchBoardState snapshot = CreateEmptySnapshot();
            snapshot.BlueOnBar = 2;
            snapshot.PinkOnBar = 1;
            snapshot.BlueBorneOff = 6;
            snapshot.PinkBorneOff = 5;

            BoardState board = BoardState.CreateFromMatchBoard(snapshot);

            Assert.AreEqual((snapshot.BlueOnBar, snapshot.PinkOnBar, snapshot.BlueBorneOff, snapshot.PinkBorneOff),
                (board.BlueOnBar, board.PinkOnBar, board.BlueBorneOff, board.PinkBorneOff));
        }

        // CP-098.
        [TestMethod]
        public void CreateFromMatchBoard_MissingSnapshot_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => BoardState.CreateFromMatchBoard(null));
        }

        // CP-099.
        [TestMethod]
        public void CreateFromMatchBoard_SnapshotHasTooFewPoints_ThrowsArgumentException()
        {
            MatchBoardState snapshot = CreateEmptySnapshot();
            var incompletePoints = new MatchPointState[PointCount - 1];
            Array.Copy(snapshot.Points, incompletePoints, incompletePoints.Length);
            snapshot.Points = incompletePoints;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        // CP-100.
        [TestMethod]
        public void CreateFromMatchBoard_SnapshotContainsNullPoint_ThrowsArgumentException()
        {
            MatchBoardState snapshot = CreateEmptySnapshot();
            snapshot.Points[PointCount - 1] = null;

            Assert.Throws<ArgumentException>(() => BoardState.CreateFromMatchBoard(snapshot));
        }

        private static MatchBoardState CreateEmptySnapshot()
        {
            var points = new MatchPointState[PointCount];
            for (int index = 0; index < PointCount; index++)
            {
                points[index] = new MatchPointState
                {
                    Number = index + FirstPointNumber,
                    Owner = CheckerColor.None
                };
            }

            return new MatchBoardState { Points = points };
        }

        private static List<(int PointNumber, int CheckerCount)> GetPlacements(BoardState board, CheckerColor color)
        {
            var placements = new List<(int PointNumber, int CheckerCount)>();
            for (int pointNumber = FirstPointNumber; pointNumber <= PointCount; pointNumber++)
            {
                BoardPoint point = board.GetPoint(pointNumber);
                if (point.Owner == color)
                {
                    placements.Add((point.Number, point.Count));
                }
            }

            return placements;
        }
    }
}
