using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.GameReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Game.Controls;
using Backgammon.Client.Views.Game.Models;

namespace Backgammon.Client.Tests.Views.Game
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class GamePageRenderingTests
    {
        private const int HostId = 1;
        private const int GuestId = 2;
        private const int FirstSource = 13;
        private const int SecondSource = 24;
        private const int FirstDestination = 10;
        private const int SecondDestination = 19;
        private const int BoardPointCount = 24;

        private GamePage _page;
        private readonly MatchSession _session = new MatchSession
        {
            RoomId = "ABC123", MatchId = "match-1", HostPlayerId = HostId, GuestPlayerId = GuestId
        };

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            SetPlayer(HostId);
        }

        [TestCleanup]
        public void ClearView()
        {
            try
            {
                if (_page != null)
                {
                    _page.turnDiceControlGame.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                    _page.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                }
            }
            finally
            {
                PlayerSessionContext.ClearSession();
            }
        }

        [TestMethod]
        public void Constructor_MissingMatch_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new GamePage(null));
        }

        [TestMethod]
        public void Constructor_ContinuingMatch_PreservesMatchSession()
        {
            _page = new GamePage(_session);

            Assert.AreSame(_session, _page.CurrentMatch);
        }

        [TestMethod]
        [DataRow(HostId, true, nameof(Resources.Message_YourTurn))]
        [DataRow(GuestId, false, nameof(Resources.Message_OpponentTurn))]
        public void RenderMatchState_WaitingForRoll_UpdatesTurnStatusAndRollButton(
            int currentPlayer, bool canRoll, string messageKey)
        {
            GamePage page = CreatePage();
            var state = CreateState(MatchPhase.WaitingForRoll, currentPlayer);
            string expected = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            page.RenderMatchState(state);

            Assert.AreEqual((expected, Visibility.Visible, canRoll),
                (page.textBlockTurnStatus.Text, page.textBlockTurnStatus.Visibility,
                    page.turnDiceControlGame.buttonRollDice.IsEnabled));
        }

        [TestMethod]
        public void RenderMatchState_WaitingForPlayers_HidesTurnStatusAndDisablesActions()
        {
            GamePage page = CreatePage();
            page.RenderMatchState(CreateState(MatchPhase.WaitingForRoll));
            MatchState preparation = CreateState(MatchPhase.WaitingForPlayers, version: 2);

            page.RenderMatchState(preparation);

            Assert.AreEqual((Visibility.Collapsed, false, false, false),
                (page.textBlockTurnStatus.Visibility, page.turnDiceControlGame.buttonRollDice.IsEnabled,
                    page.buttonUndoMove.IsEnabled, page.buttonConfirmTurn.IsEnabled));
        }

        [TestMethod]
        public void RenderMatchState_SnapshotHasCheckers_CopiesBoardAndSharedPot()
        {
            GamePage page = CreatePage();
            MatchState state = CreateState(MatchPhase.WaitingForRoll);
            state.SharedPot = 35;
            state.Board.Points[FirstSource - 1].Count = 2;
            state.Board.Points[FirstSource - 1].Owner = CheckerColor.Blue;
            state.Board.PinkOnBar = 1;

            page.RenderMatchState(state);

            var checkers = page.boardControlGame.CanvasBoard.Children.OfType<CheckerControl>().ToArray();
            Assert.AreEqual(("35", 2, 1), (page.textBlockSharedPot.Text,
                checkers.Count(checker => checker.CheckerColor == CheckerColor.Blue),
                checkers.Count(checker => checker.CheckerColor == CheckerColor.Pink)));
        }

        [TestMethod]
        public void RenderMatchState_OlderSnapshot_KeepsLatestSharedPot()
        {
            GamePage page = CreatePage();
            MatchState newest = CreateState(MatchPhase.WaitingForRoll, version: 3);
            newest.SharedPot = 40;
            MatchState stale = CreateState(MatchPhase.WaitingForRoll, version: 2);
            stale.SharedPot = 20;
            page.RenderMatchState(newest);

            bool updated = page.RenderMatchState(stale);

            Assert.AreEqual((false, "40"), (updated, page.textBlockSharedPot.Text));
        }

        [TestMethod]
        [DataRow(HostId, "01:10")]
        [DataRow(GuestId, "00:42")]
        public void RenderMatchState_ClockSnapshot_ShowsRemainingTimeForLocalPlayer(int localPlayer, string expected)
        {
            SetPlayer(localPlayer);
            GamePage page = CreatePage();
            MatchState state = CreateState(MatchPhase.WaitingForRoll);
            state.Clock.HostRemainingTime = TimeSpan.FromSeconds(70);
            state.Clock.GuestRemainingTime = TimeSpan.FromSeconds(42);

            page.RenderMatchState(state);

            Assert.AreEqual(expected, page.matchClockControlGame.textBlockGlobalTime.Text);
        }

        [TestMethod]
        public void RenderMatchState_InitialSnapshotAlreadyHasCaptures_DoesNotReplayNotice()
        {
            GamePage page = CreatePage();
            MatchState state = CreateState(MatchPhase.WaitingForRoll);
            state.CaptureNumber = 4;

            page.RenderMatchState(state);

            Assert.IsNull(page.contentControlCaptureNotice.Content);
        }

        [TestMethod]
        public void RenderMatchState_CaptureCountIncreases_ShowsCaptureNotice()
        {
            GamePage page = CreatePage();
            page.RenderMatchState(CreateState(MatchPhase.WaitingForRoll));
            MatchState next = CreateState(MatchPhase.WaitingForRoll, version: 2);
            next.CaptureNumber = 1;

            page.RenderMatchState(next);

            var notice = (CaptureNoticeControl)page.contentControlCaptureNotice.Content;
            Assert.AreEqual(Resources.TextBlock_CheckerCapturedMessage, notice.textBlockCaptureMessage.Text);
        }

        [TestMethod]
        public void CaptureNotice_DisplayFinishes_GamePageRemovesNotice()
        {
            GamePage page = CreatePage();
            page.RenderMatchState(CreateState(MatchPhase.WaitingForRoll));
            MatchState next = CreateState(MatchPhase.WaitingForRoll, version: 2);
            next.CaptureNumber = 1;
            page.RenderMatchState(next);
            object initialNotice = page.contentControlCaptureNotice.Content;

            DispatcherWait.Until(() => page.contentControlCaptureNotice.Content == null);

            Assert.IsInstanceOfType<CaptureNoticeControl>(initialNotice);
        }

        [TestMethod]
        public void UpdateMatchAnnouncement_WaitingForPlayers_ShowsWaitingMessage()
        {
            GamePage page = CreatePage();

            page.UpdateMatchAnnouncement(new MatchPreparation { Phase = MatchPhase.WaitingForPlayers });

            var control = (MatchStartControl)page.contentControlMatchStart.Content;
            Assert.AreEqual((Resources.Message_MatchWaitingForPlayers, Visibility.Collapsed),
                (control.textBlockAnnouncement.Text, control.textBlockCountdown.Visibility));
        }

        [TestMethod]
        public void UpdateMatchAnnouncement_ServerCountdownDeadline_DeterminesDisplayedDuration()
        {
            GamePage page = CreatePage();
            DateTime serverTime = new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
            var preparation = new MatchPreparation
            {
                Phase = MatchPhase.StartingCountdown,
                ServerTimeUtc = serverTime,
                CountdownEndsAtUtc = serverTime.AddSeconds(3)
            };

            page.UpdateMatchAnnouncement(preparation);

            var control = (MatchStartControl)page.contentControlMatchStart.Content;
            Assert.AreEqual((Resources.Message_MatchStarting, "3"),
                (control.textBlockAnnouncement.Text, control.textBlockCountdown.Text));
        }

        [TestMethod]
        public void UpdateMatchAnnouncement_RepeatedWaitingSnapshot_ReusesAnnouncementControl()
        {
            GamePage page = CreatePage();
            var preparation = new MatchPreparation { Phase = MatchPhase.WaitingForPlayers };
            page.UpdateMatchAnnouncement(preparation);
            object first = page.contentControlMatchStart.Content;

            page.UpdateMatchAnnouncement(preparation);

            Assert.AreSame(first, page.contentControlMatchStart.Content);
        }

        [TestMethod]
        public void UpdateMatchAnnouncement_OpeningRollStarts_RemovesWaitingAnnouncement()
        {
            GamePage page = CreatePage();
            page.UpdateMatchAnnouncement(new MatchPreparation { Phase = MatchPhase.WaitingForPlayers });

            page.UpdateMatchAnnouncement(new MatchPreparation { Phase = MatchPhase.OpeningRoll });

            Assert.IsNull(page.contentControlMatchStart.Content);
        }

        [TestMethod]
        [DataRow(true, FirstSource)]
        [DataRow(false, SecondSource)]
        public void SelectDie_AvailableMovesDiffer_HighlightsSourcesUsingThatDie(bool firstDie, int expectedPoint)
        {
            GamePage page = RenderMovement();

            SelectDie(page, firstDie);

            int[] highlighted = page.boardControlGame.CanvasBoard.Children.OfType<CheckerControl>()
                .Where(checker => checker.IsHighlighted).Select(checker => checker.PointNumber).ToArray();
            CollectionAssert.AreEqual(new[] { expectedPoint }, highlighted);
        }

        [TestMethod]
        [DataRow(HostId, true, false)]
        [DataRow(GuestId, false, true)]
        public void SelectChecker_BearingOffIsLegal_HighlightsOnlyLocalPlayersArea(
            int localPlayer, bool expectedBlue, bool expectedPink)
        {
            SetPlayer(localPlayer);
            GamePage page = CreatePage();
            MatchState state = CreateMovingState(localPlayer);
            state.Turn.AvailableMoves = new[]
            {
                CreateMove(FirstSource, BoardPointSelection.BorneOffDestinationPointNumber, firstDie: true)
            };
            page.RenderMatchState(state);
            WaitForDice(page);

            SelectChecker(page, FirstSource);

            Assert.AreEqual((expectedBlue, expectedPink),
                (page.boardControlGame.blueBorneOffArea.IsHitTestVisible, page.boardControlGame.pinkBorneOffArea.IsHitTestVisible));
        }

        [TestMethod]
        public void SelectDie_SourcePreviouslySelected_ClearsOldDestinationHighlight()
        {
            GamePage page = RenderMovement();
            SelectChecker(page, FirstSource);
            Polygon destination = GetDestinationPolygon(page, FirstDestination);
            Color highlighted = ((SolidColorBrush)destination.Fill).Color;

            SelectDie(page, firstDie: false);

            Assert.AreEqual((true, Colors.Transparent),
                (highlighted != Colors.Transparent, ((SolidColorBrush)destination.Fill).Color));
        }

        [TestMethod]
        public void GetSelectedMove_TwoMovesShareDestination_MatchesSelectedDie()
        {
            GamePage page = CreatePage();
            MatchState state = CreateMovingState(HostId);
            CheckerMove first = CreateMove(FirstSource, FirstDestination, firstDie: true);
            CheckerMove second = CreateMove(FirstSource, FirstDestination, firstDie: false);
            state.Turn.AvailableMoves = new[] { first, second };
            page.RenderMatchState(state);
            WaitForDice(page);
            SelectDie(page, firstDie: false);
            SelectChecker(page, FirstSource);

            CheckerMove move = page.GetSelectedMove(FirstDestination);

            Assert.AreSame(second, move);
        }

        [TestMethod]
        public void GetSelectedMove_DestinationNeedsOtherDie_ThrowsArgumentException()
        {
            GamePage page = CreatePage();
            MatchState state = CreateMovingState(HostId);
            state.Turn.AvailableMoves = new[]
            {
                CreateMove(FirstSource, FirstDestination, firstDie: true),
                CreateMove(FirstSource, SecondDestination, firstDie: false)
            };
            page.RenderMatchState(state);
            WaitForDice(page);
            SelectChecker(page, FirstSource);

            Assert.Throws<ArgumentException>(() => page.GetSelectedMove(SecondDestination));
        }

        [TestMethod]
        public void RenderMatchState_OtherPlayersTurn_DisablesUndoAndConfirmationEvenIfMovesExist()
        {
            GamePage page = CreatePage();
            MatchState state = CreateMovingState(GuestId);
            state.Turn.CanConfirm = true;
            state.Turn.CanUndo = true;

            page.RenderMatchState(state);

            Assert.AreEqual((false, false), (page.buttonUndoMove.IsEnabled, page.buttonConfirmTurn.IsEnabled));
        }

        private GamePage CreatePage()
        {
            _page = new GamePage(_session, null, () => true);
            return _page;
        }

        private GamePage RenderMovement()
        {
            GamePage page = CreatePage();
            MatchState state = CreateMovingState(HostId);
            page.RenderMatchState(state);
            WaitForDice(page);
            return page;
        }

        private static MatchState CreateState(MatchPhase phase, int currentPlayer = HostId, long version = 1)
        {
            return new MatchState
            {
                Version = version,
                Phase = phase,
                Board = new MatchBoardState
                {
                    Points = Enumerable.Range(1, BoardPointCount)
                        .Select(number => new MatchPointState { Number = number }).ToArray()
                },
                Turn = new MatchTurnState
                {
                    CurrentPlayerId = currentPlayer, Dice = new MatchDiceState(), AvailableMoves = Array.Empty<CheckerMove>()
                },
                Clock = new MatchClockState()
            };
        }

        private static MatchState CreateMovingState(int currentPlayer)
        {
            MatchState state = CreateState(MatchPhase.MovingCheckers, currentPlayer);
            CheckerColor color = currentPlayer == HostId ? CheckerColor.Blue : CheckerColor.Pink;
            state.Board.Points[FirstSource - 1].Owner = color;
            state.Board.Points[FirstSource - 1].Count = 1;
            state.Board.Points[SecondSource - 1].Owner = color;
            state.Board.Points[SecondSource - 1].Count = 1;
            state.Turn.Dice = new MatchDiceState
            {
                FirstDieValue = 3, SecondDieValue = 5, FirstDieRemainingUses = 1, SecondDieRemainingUses = 1
            };
            state.Turn.AvailableMoves = new[]
            {
                CreateMove(FirstSource, FirstDestination, firstDie: true),
                CreateMove(SecondSource, SecondDestination, firstDie: false)
            };
            return state;
        }

        private static CheckerMove CreateMove(int source, int destination, bool firstDie)
        {
            return new CheckerMove
            {
                SourcePointNumber = source,
                DestinationPointNumber = destination,
                FirstDieUses = firstDie ? 1 : 0,
                SecondDieUses = firstDie ? 0 : 1
            };
        }

        private static void SetPlayer(int playerId)
        {
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = playerId });
        }

        private static void WaitForDice(GamePage page)
        {
            DispatcherWait.Until(() => page.turnDiceControlGame.SelectedDieIndex != 0);
        }

        private static void SelectDie(GamePage page, bool firstDie)
        {
            if (firstDie)
            {
                page.turnDiceControlGame.radioButtonFirstDie.IsChecked = true;
            }
            else
            {
                page.turnDiceControlGame.radioButtonSecondDie.IsChecked = true;
            }
        }

        private static void SelectChecker(GamePage page, int point)
        {
            CheckerControl checker = page.boardControlGame.CanvasBoard.Children.OfType<CheckerControl>()
                .Single(item => item.PointNumber == point);
            WpfViewInput.ReleaseLeftButton(checker);
        }

        private static Polygon GetDestinationPolygon(GamePage page, int point)
        {
            int index = point > 12 ? point - 13 : BoardPointCount - point;
            return page.boardControlGame.CanvasBoard.Children.OfType<Polygon>().ElementAt(index);
        }
    }
}
