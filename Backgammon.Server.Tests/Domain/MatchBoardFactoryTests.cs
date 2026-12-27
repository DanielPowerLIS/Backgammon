using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Server.Domain;
using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Tests.Domain
{
    [TestClass]
    public class MatchBoardFactoryTests
    {
        [TestMethod]
        public void CreateInitial_BlueBack_HasTwo()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[23];

            Assert.IsTrue(point.Owner == CheckerColor.Blue && point.Count == 2);
        }

        [TestMethod]
        public void CreateInitial_BlueMid_HasFive()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[12];

            Assert.IsTrue(point.Owner == CheckerColor.Blue && point.Count == 5);
        }

        [TestMethod]
        public void CreateInitial_BlueOuter_HasThree()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[7];

            Assert.IsTrue(point.Owner == CheckerColor.Blue && point.Count == 3);
        }

        [TestMethod]
        public void CreateInitial_BlueHome_HasFive()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[5];

            Assert.IsTrue(point.Owner == CheckerColor.Blue && point.Count == 5);
        }

        [TestMethod]
        public void CreateInitial_PinkBack_HasTwo()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[0];

            Assert.IsTrue(point.Owner == CheckerColor.Pink && point.Count == 2);
        }

        [TestMethod]
        public void CreateInitial_PinkMid_HasFive()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[11];

            Assert.IsTrue(point.Owner == CheckerColor.Pink && point.Count == 5);
        }

        [TestMethod]
        public void CreateInitial_PinkOuter_HasThree()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[16];

            Assert.IsTrue(point.Owner == CheckerColor.Pink && point.Count == 3);
        }

        [TestMethod]
        public void CreateInitial_PinkHome_HasFive()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            MatchPointState point = board.Points[18];

            Assert.IsTrue(point.Owner == CheckerColor.Pink && point.Count == 5);
        }

        [TestMethod]
        public void CreateInitial_BlueCheckers_TotalsFifteen()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            int total = board.Points
                .Where(point => point.Owner == CheckerColor.Blue)
                .Sum(point => point.Count);

            Assert.AreEqual(15, total);
        }

        [TestMethod]
        public void CreateInitial_PinkCheckers_TotalsFifteen()
        {
            MatchBoardState board = MatchBoardFactory.CreateInitial();

            int total = board.Points
                .Where(point => point.Owner == CheckerColor.Pink)
                .Sum(point => point.Count);

            Assert.AreEqual(15, total);
        }
    }
}
