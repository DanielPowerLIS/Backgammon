using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.GameReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Pages;

using GameMatchFault = Backgammon.Client.GameReference.MatchFault;

namespace Backgammon.Client.Tests.Views.Game
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class GameReconnectTests
    {
        private readonly List<bool> _progress = new List<bool>();
        private readonly List<int> _delays = new List<int>();
        private Frame _frame;
        private GamePage _page;
        private Func<Task> _connect;
        private Task _restore = Task.CompletedTask;
        private bool _active = true;
        private bool _retry;
        private int _attempts;
        private int _prompts;
        private int _restorations;

        [TestInitialize]
        public void OpenGame()
        {
            WpfTestApplication.LoadResources();
            _page = new GamePage(new MatchSession { RoomId = "ABC123", MatchId = "match-1" });
            _frame = new Frame();
            WpfViewInput.Navigate(_frame, _page);
        }

        [TestCleanup]
        public void ClearGame()
        {
            _page?.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
        }

        [TestMethod]
        public void Recover_WhileReconnectIsPending_DisablesBoardAndTurnControls()
        {
            var pending = new TaskCompletionSource<bool>();
            _connect = () => pending.Task;
            _page.boardControlGame.IsEnabled = true;
            _page.turnDiceControlGame.IsEnabled = true;
            _page.buttonUndoMove.IsEnabled = true;
            _page.buttonConfirmTurn.IsEnabled = true;

            Task recovery = DispatcherWait.StartTask(Recover);
            bool inputEnabled = _page.boardControlGame.IsEnabled || _page.turnDiceControlGame.IsEnabled ||
                _page.buttonUndoMove.IsEnabled || _page.buttonConfirmTurn.IsEnabled;
            pending.SetResult(true);
            Finish(recovery);

            Assert.IsFalse(inputEnabled);
        }

        [TestMethod]
        public void Recover_OnFirstSuccess_RestoresGameAndDismissesProgress()
        {
            var pending = new TaskCompletionSource<bool>();
            _restore = pending.Task;

            Task recovery = DispatcherWait.StartTask(Recover);
            bool completedBeforeRestore = recovery.IsCompleted;
            pending.SetResult(true);
            Finish(recovery);

            Assert.AreEqual((1, 1, 0, "True,False", false),
                (_attempts, _restorations, _prompts, string.Join(",", _progress), completedBeforeRestore));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ConnectionLost, 1, "1")]
        [DataRow(ViewServiceFailure.ConnectionLost, 2, "1,2")]
        [DataRow(ViewServiceFailure.Timeout, 1, "1")]
        [DataRow(ViewServiceFailure.Timeout, 2, "1,2")]
        public void Recover_TransientFailures_RetriesBeforeAskingPlayer(
            ViewServiceFailure failure, int transientFailures, string expectedDelays)
        {
            Exception error = failure.CreateException<GameMatchFault>();
            _connect = () => _attempts <= transientFailures ? Task.FromException(error) : Task.CompletedTask;

            DispatcherWait.Complete(Recover);

            Assert.AreEqual((transientFailures + 1, expectedDelays, 1, 0),
                (_attempts, string.Join(",", _delays), _restorations, _prompts));
        }

        [TestMethod]
        public void Recover_WhenPlayerDeclinesAnotherGroupOfAttempts_ReturnsToMainMenu()
        {
            var error = new CommunicationException("The match channel closed.");
            _connect = () => Task.FromException(error);

            DispatcherWait.Complete(Recover);
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));

            Assert.AreEqual((3, 1, 0, typeof(MainMenu)), (_attempts, _prompts, _restorations, _frame.Content.GetType()));
        }

        [TestMethod]
        public void Recover_WhenPlayerAcceptsRetry_OpensAnotherReconnectionRound()
        {
            var error = new TimeoutException("The match channel timed out.");
            _connect = () => _attempts <= 3 ? Task.FromException(error) : Task.CompletedTask;
            _retry = true;

            DispatcherWait.Complete(Recover);

            Assert.AreEqual((4, 1, 1, "True,False,True,False"),
                (_attempts, _prompts, _restorations, string.Join(",", _progress)));
        }

        [TestMethod]
        public void Recover_WhenServerRejectsMatch_StopsWithoutRetrying()
        {
            var fault = new FaultException<GameMatchFault>(
                new GameMatchFault { ErrorCode = ErrorCodes.PreparationTimedOut });
            _connect = () => Task.FromException(fault);

            DispatcherWait.Complete(Recover);

            Assert.AreEqual((1, 0, 0, "True,False"), (_attempts, _prompts, _restorations, string.Join(",", _progress)));
        }

        [TestMethod]
        public void Recover_WhenGameIsNoLongerActive_DoesNotStartReconnection()
        {
            _active = false;

            DispatcherWait.Complete(Recover);

            Assert.AreEqual((0, 0), (_attempts, _progress.Count));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void Recover_ReplyArrivesAfterGameCloses_DismissesProgressWithoutRestoring(bool succeeded)
        {
            var pending = new TaskCompletionSource<bool>();
            _connect = () => pending.Task;
            Task recovery = DispatcherWait.StartTask(Recover);

            _active = false;
            if (succeeded)
            {
                pending.SetResult(true);
            }
            else
            {
                pending.SetException(new TimeoutException("The reply was late."));
            }
            Finish(recovery);

            Assert.AreEqual((1, 0, 0, "True,False"), (_attempts, _restorations, _prompts, string.Join(",", _progress)));
        }

        private Task Recover()
        {
            return _page.RecoverConnectionAsync(() => _active, Connect, Restore, _progress.Add, AskToRetry, RecordDelay);
        }

        private Task Connect()
        {
            _attempts++;
            return _connect == null ? Task.CompletedTask : _connect();
        }

        private Task Restore()
        {
            _restorations++;
            return _restore;
        }

        private bool AskToRetry()
        {
            _prompts++;
            return _retry;
        }

        private Task RecordDelay(int attempt)
        {
            _delays.Add(attempt);
            return Task.CompletedTask;
        }

        private static void Finish(Task recovery)
        {
            DispatcherWait.Until(() => recovery.IsCompleted);
            recovery.GetAwaiter().GetResult();
        }
    }
}
