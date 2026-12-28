using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class DiceRollDialogTests
    {
        private const int NoRoll = 0;
        private const int FirstRound = 1;

        private DiceRollDialog _dialog;

        [TestInitialize]
        public void CreateDialog()
        {
            _dialog = new DiceRollDialog(isHost: true);
        }

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.CloseForNavigation();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void ApplyMatchPreparation_MissingPreparationOrRoll_ThrowsArgumentException(bool missingPreparation)
        {
            MatchPreparation preparation = missingPreparation ? null : new MatchPreparation();

            Assert.Throws<ArgumentException>(() => _dialog.ApplyMatchPreparation(preparation));
        }

        [TestMethod]
        public void ApplyMatchPreparation_NoPlayerHasRolled_ShowsReadyState()
        {
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.OpeningRoll, NoRoll, NoRoll);

            _dialog.ApplyMatchPreparation(preparation);

            Assert.AreEqual((true, false, Visibility.Hidden, Visibility.Hidden, Resources.Message_OpeningRollReady),
                (_dialog.buttonRollDie.IsEnabled, _dialog.buttonContinue.IsEnabled, _dialog.dieControlFirst.Visibility,
                    _dialog.dieControlSecond.Visibility, _dialog.textBlockRollStatus.Text));
        }

        [TestMethod]
        public void ApplyMatchPreparation_StaleVersion_KeepsCurrentRollAvailable()
        {
            MatchPreparation current = CreatePreparation(2, MatchPhase.OpeningRoll, NoRoll, NoRoll);
            MatchPreparation stale = CreatePreparation(1, MatchPhase.WaitingForPlayers, NoRoll, NoRoll);
            _dialog.ApplyMatchPreparation(current);

            _dialog.ApplyMatchPreparation(stale);

            Assert.IsTrue(_dialog.buttonRollDie.IsEnabled);
        }

        [TestMethod]
        public void RollClick_FirstRound_ReportsRoundAndRejectsRepeatedClick()
        {
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.OpeningRoll, NoRoll, NoRoll);
            var rounds = new List<int>();
            _dialog.RollSelected += rounds.Add;
            _dialog.ApplyMatchPreparation(preparation);

            ClickRollButton();
            ClickRollButton();

            CollectionAssert.AreEqual(new[] { FirstRound }, rounds);
        }

        [TestMethod]
        public void ShowRollError_RollRequestFailed_ShowsErrorAndAllowsRetry()
        {
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.OpeningRoll, NoRoll, NoRoll);
            var rounds = new List<int>();
            _dialog.RollSelected += rounds.Add;
            _dialog.ApplyMatchPreparation(preparation);
            ClickRollButton();

            _dialog.ShowRollError();

            Assert.AreEqual((true, Resources.Message_OpeningRollError),
                (_dialog.buttonRollDie.IsEnabled, _dialog.textBlockRollStatus.Text));
        }

        [TestMethod]
        public void ApplyMatchPreparation_OnlyHostRolled_WaitsForOtherPlayerAfterAnimation()
        {
            const int hostRoll = 4;
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.OpeningRoll, hostRoll, NoRoll);
            string expectedStatus = Resources.Message_OpeningRollWaiting;

            _dialog.ApplyMatchPreparation(preparation);

            DispatcherWait.Until(() => _dialog.textBlockRollStatus.Text == expectedStatus);
            Assert.AreEqual((false, false, hostRoll, Visibility.Hidden),
                (_dialog.buttonRollDie.IsEnabled, _dialog.buttonContinue.IsEnabled,
                    _dialog.dieControlFirst.DieValue, _dialog.dieControlSecond.Visibility));
        }

        [TestMethod]
        public void RollClick_TiedOpeningRoll_RequestsNextRound()
        {
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.OpeningRoll, 3, 3);
            var rounds = new List<int>();
            _dialog.RollSelected += rounds.Add;
            _dialog.ApplyMatchPreparation(preparation);
            DispatcherWait.Until(() => _dialog.buttonRollDie.IsEnabled);

            ClickRollButton();

            CollectionAssert.AreEqual(new[] { FirstRound + 1 }, rounds);
        }

        [TestMethod]
        public void ApplyMatchPreparation_HostWinsOpeningRoll_AllowsContinueAndShowsWhoStarts()
        {
            MatchPreparation preparation = CreatePreparation(1, MatchPhase.WaitingForRoll, 5, 2);

            _dialog.ApplyMatchPreparation(preparation);

            DispatcherWait.Until(() => _dialog.buttonContinue.IsEnabled);
            Assert.AreEqual((false, Resources.Message_OpeningRollYouStart),
                (_dialog.buttonRollDie.IsEnabled, _dialog.textBlockRollStatus.Text));
        }

        private void ClickRollButton()
        {
            _dialog.buttonRollDie.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static MatchPreparation CreatePreparation(long version, MatchPhase phase, int hostRoll, int guestRoll)
        {
            return new MatchPreparation
            {
                Phase = phase,
                Version = version,
                OpeningRoll = new MatchOpeningRollState
                {
                    RoundNumber = FirstRound,
                    HostDieValue = hostRoll,
                    GuestDieValue = guestRoll
                }
            };
        }
    }
}
