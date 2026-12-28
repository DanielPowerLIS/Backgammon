using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.GameReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Game.Controls;

namespace Backgammon.Client.Tests.Views.Game.Controls
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class TurnDiceControlTests
    {
        [TestMethod]
        [DataRow(true, true)]
        [DataRow(false, false)]
        public void ApplyMatchState_WaitingForRoll_EnablesRollOnlyForLocalTurn(bool isLocalTurn, bool expectedEnabled)
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState state = CreateState(MatchPhase.WaitingForRoll, 0, 0, 0, 0);

            control.ApplyMatchState(state, isLocalTurn, CheckerColor.Blue);

            Assert.AreEqual(expectedEnabled, control.buttonRollDice.IsEnabled);
        }

        [TestMethod]
        public void RollClick_LocalTurnWaitingForRoll_RaisesRollSelectedOnce()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState state = CreateState(MatchPhase.WaitingForRoll, 0, 0, 0, 0);
            control.ApplyMatchState(state, isLocalTurn: true, CheckerColor.Blue);
            var senders = new List<object>();
            control.RollSelected += (sender, args) => senders.Add(sender);

            control.buttonRollDice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            CollectionAssert.AreEqual(new[] { control }, senders);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void ApplyMatchState_TurnOrDiceMissing_ThrowsArgumentException(bool missingTurn)
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            var state = new MatchState
            {
                Phase = MatchPhase.MovingCheckers,
                Turn = missingTurn ? null : new MatchTurnState()
            };

            Assert.Throws<ArgumentException>(() => control.ApplyMatchState(state, true, CheckerColor.Blue));
        }

        [TestMethod]
        public void ApplyMatchState_ReturnsToWaitingForRoll_HidesPreviousDice()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState moving = CreateState(MatchPhase.MovingCheckers, 3, 3, 2, 2);
            MatchState waiting = CreateState(MatchPhase.WaitingForRoll, 0, 0, 0, 0);
            control.ApplyMatchState(moving, true, CheckerColor.Blue);

            control.ApplyMatchState(waiting, false, CheckerColor.Pink);

            Assert.AreEqual((Visibility.Collapsed, Visibility.Collapsed, 0),
                (control.GridDice.Visibility, control.textBlockDoubles.Visibility, control.SelectedDieIndex));
        }

        [TestMethod]
        public void ApplyMatchState_OneDieIsMissing_KeepsDiceHidden()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState state = CreateState(MatchPhase.MovingCheckers, 5, 0, 1, 0);

            control.ApplyMatchState(state, true, CheckerColor.Blue);

            Assert.AreEqual(Visibility.Collapsed, control.GridDice.Visibility);
        }

        [TestMethod]
        public void RollClick_OpponentsTurn_IgnoresClick()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState waiting = CreateState(MatchPhase.WaitingForRoll, 0, 0, 0, 0);
            control.ApplyMatchState(waiting, false, CheckerColor.Blue);
            var senders = new List<object>();
            control.RollSelected += (sender, args) => senders.Add(sender);

            control.buttonRollDice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.HasCount(0, senders);
        }

        [TestMethod]
        public void SetRolling_PendingRollEnds_RestoresRollButton()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState waiting = CreateState(MatchPhase.WaitingForRoll, 0, 0, 0, 0);
            control.ApplyMatchState(waiting, true, CheckerColor.Blue);

            control.SetRolling(true);
            bool enabledDuringRoll = control.buttonRollDice.IsEnabled;
            control.SetRolling(false);

            Assert.AreEqual((false, true), (enabledDuringRoll, control.buttonRollDice.IsEnabled));
        }

        [TestMethod]
        public void ApplyMatchState_FirstDieSpent_SelectsSecondDieAfterAnimation()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState state = CreateState(MatchPhase.MovingCheckers, 3, 5, 0, 1);

            control.ApplyMatchState(state, true, CheckerColor.Blue);

            try
            {
                DispatcherWait.Until(() => control.radioButtonSecondDie.IsEnabled);
                Assert.AreEqual((2, false, true),
                    (control.SelectedDieIndex, control.radioButtonFirstDie.IsEnabled,
                        control.radioButtonSecondDie.IsEnabled));
            }
            finally
            {
                control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            }
        }

        [TestMethod]
        public void ApplyMatchState_Doubles_ShowsFinalFacesAndRemainingUses()
        {
            WpfTestApplication.LoadResources();
            var control = new TurnDiceControl();
            MatchState state = CreateState(MatchPhase.MovingCheckers, 4, 4, 2, 2);
            string usesText = string.Format(Resources.Label_DieUsesFormat, 2);

            control.ApplyMatchState(state, true, CheckerColor.Pink);

            try
            {
                DispatcherWait.Until(() => control.radioButtonFirstDie.IsEnabled);
                Assert.AreEqual((Visibility.Visible, 4, 4, usesText, usesText),
                    (control.textBlockDoubles.Visibility,
                        control.dieControlFirst.DieValue, control.dieControlSecond.DieValue,
                        control.textBlockFirstDieUses.Text, control.textBlockSecondDieUses.Text));
            }
            finally
            {
                control.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            }
        }

        private static MatchState CreateState(
            MatchPhase phase, int firstValue, int secondValue, int firstUses, int secondUses)
        {
            return new MatchState
            {
                Phase = phase,
                Turn = new MatchTurnState
                {
                    Dice = new MatchDiceState
                    {
                        FirstDieValue = firstValue,
                        SecondDieValue = secondValue,
                        FirstDieRemainingUses = firstUses,
                        SecondDieRemainingUses = secondUses
                    }
                }
            };
        }
    }
}
