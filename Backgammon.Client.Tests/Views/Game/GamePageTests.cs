using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Game;

namespace Backgammon.Client.Tests.Views.Game
{
    [TestClass]
    public sealed class GamePageTests
    {
        [TestMethod]
        [DataRow(MatchEndReason.TimeExpired, true, nameof(Resources.Message_MatchWonByTimeout))]
        [DataRow(MatchEndReason.TimeExpired, false, nameof(Resources.Message_MatchLostByTimeout))]
        [DataRow(MatchEndReason.AllCheckersBorneOff, true, nameof(Resources.Message_MatchWonByCheckers))]
        [DataRow(MatchEndReason.AllCheckersBorneOff, false, nameof(Resources.Message_MatchLostByCheckers))]
        public void GetMatchResultMessage_CompletedMatch_SelectsMessageForReasonAndOutcome(
            MatchEndReason reason, bool won, string expectedKey)
        {
            var result = new MatchResult { Reason = reason };
            string expected = Resources.ResourceManager.GetString(expectedKey, Resources.Culture);

            string message = GamePage.GetMatchResultMessage(result, won);

            Assert.AreEqual(expected, message);
        }

        [TestMethod]
        public void GetMatchResultMessage_WinSavePending_AppendsSaveWarning()
        {
            var result = new MatchResult { Reason = MatchEndReason.TimeExpired, IsSavePending = true };
            string expected = Resources.Message_MatchWonByTimeout + Environment.NewLine +
                Resources.Message_MatchWinSavePending;

            string message = GamePage.GetMatchResultMessage(result, hasWon: true);

            Assert.AreEqual(expected, message);
        }

        [TestMethod]
        public void GetMatchResultMessage_OpponentsWinSavePending_ShowsOnlyLossMessage()
        {
            var result = new MatchResult { Reason = MatchEndReason.AllCheckersBorneOff, IsSavePending = true };

            string message = GamePage.GetMatchResultMessage(result, hasWon: false);

            Assert.AreEqual(Resources.Message_MatchLostByCheckers, message);
        }

        [TestMethod]
        public void GetMatchResultMessage_MissingEndReason_ThrowsArgumentOutOfRangeException()
        {
            var result = new MatchResult { Reason = MatchEndReason.None };

            Assert.Throws<ArgumentOutOfRangeException>(() => GamePage.GetMatchResultMessage(result, true));
        }
    }
}
