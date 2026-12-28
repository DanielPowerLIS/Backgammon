using System;
using System.ServiceModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.LobbyReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Pages;

using LobbyData = Backgammon.Client.PreinitiationReference.Lobby;
using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class LobbyFlowTests
    {
        private const int HostId = 41;
        private const int GuestId = 42;
        private const string RoomCode = "ABC123";
        private const string MatchId = "match-41";

        private Frame _frame;
        private LobbyPage _page;
        private Window _owner;
        private bool _loaded = true;
        private int _closedConnections;
        private (string Title, string Message, AlertType Type) _alert;

        public enum MatchEntryFailure
        {
            MissingSession,
            ServiceFault,
            ConnectionLost,
            Timeout
        }

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            _frame = new Frame();
            _owner = new Window();
        }

        [TestCleanup]
        public void ClearContexts()
        {
            _page?.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            _owner?.Close();
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void PlayClick_WhenHostStartsMatch_OpensReturnedGame()
        {
            MatchSession match = CreateMatch();
            OpenLobby(start: () => Task.FromResult(match));

            WpfViewInput.Click(_page.buttonPlay);
            WaitForNavigation();

            Assert.AreSame(match, (_frame.Content as GamePage)?.CurrentMatch);
        }

        [TestMethod]
        [DataRow(MatchEntryFailure.MissingSession)]
        [DataRow(MatchEntryFailure.ServiceFault)]
        [DataRow(MatchEntryFailure.ConnectionLost)]
        [DataRow(MatchEntryFailure.Timeout)]
        public void StartMatch_WhenRequestFails_ShowsHostErrorAndAllowsRetry(MatchEntryFailure issue)
        {
            Exception error = EntryFailure(issue);
            OpenLobby(start: () => Task.FromException<MatchSession>(error));

            DispatcherWait.Complete(_page.StartMatchAsync);

            Assert.AreEqual((Resources.Message_MatchStartError, true, (object)_page),
                (_alert.Message, _page.buttonPlay.IsEnabled, _frame.Content));
        }

        [TestMethod]
        public void StartMatch_WhileRequestIsPending_DisablesLobbyActions()
        {
            var pending = new TaskCompletionSource<MatchSession>();
            OpenLobby(start: () => pending.Task);
            Task start = DispatcherWait.StartTask(_page.StartMatchAsync);

            bool enabled = _page.IsEnabled;
            CompleteStart(pending, start);

            Assert.IsFalse(enabled);
        }

        [TestMethod]
        public void StartMatch_WhileAlreadyStarting_DoesNotSendDuplicateRequest()
        {
            var pending = new TaskCompletionSource<MatchSession>();
            int calls = 0;
            Task<MatchSession> Start()
            {
                calls++;
                return pending.Task;
            }
            OpenLobby(start: Start);
            Task start = DispatcherWait.StartTask(_page.StartMatchAsync);

            DispatcherWait.Complete(_page.StartMatchAsync);
            CompleteStart(pending, start);

            Assert.AreEqual(1, calls);
        }

        [TestMethod]
        public void StartMatch_WithNoGuest_DoesNotRequestMatch()
        {
            OpenLobby(hasGuest: false, start: UnexpectedStart);

            DispatcherWait.Complete(_page.StartMatchAsync);

            Assert.AreSame(_page, _frame.Content);
        }

        [TestMethod]
        public void StartMatch_ResponseAfterUnloading_DoesNotNavigate()
        {
            var pending = new TaskCompletionSource<MatchSession>();
            OpenLobby(start: () => pending.Task);
            Task start = DispatcherWait.StartTask(_page.StartMatchAsync);

            _loaded = false;
            CompleteStart(pending, start);

            Assert.AreEqual(((object)_page, true), (_frame.Content, _page.IsEnabled));
        }

        [TestMethod]
        public void JoinPendingMatch_AsGuest_ForwardsMatchIdentifiersAndOpensGame()
        {
            MatchSession match = CreateMatch();
            (string Room, string Match) sent = default;
            Task<MatchSession> Join(string roomId, string matchId)
            {
                sent = (roomId, matchId);
                return Task.FromResult(match);
            }
            OpenLobby(host: false, join: Join);
            LobbyContext.RegisterMatchStarted(RoomCode, MatchId);

            DispatcherWait.Complete(_page.JoinPendingMatchAsync);
            WaitForNavigation();

            Assert.AreEqual(((RoomCode, MatchId), match), (sent, (_frame.Content as GamePage)?.CurrentMatch));
        }

        [TestMethod]
        [DataRow(MatchEntryFailure.MissingSession)]
        [DataRow(MatchEntryFailure.ServiceFault)]
        [DataRow(MatchEntryFailure.ConnectionLost)]
        [DataRow(MatchEntryFailure.Timeout)]
        public void JoinPendingMatch_WhenRequestFails_ShowsGuestErrorAndRestoresLobby(MatchEntryFailure issue)
        {
            Exception error = EntryFailure(issue);
            OpenLobby(host: false, join: (room, match) => Task.FromException<MatchSession>(error));
            LobbyContext.RegisterMatchStarted(RoomCode, MatchId);

            DispatcherWait.Complete(_page.JoinPendingMatchAsync);

            Assert.AreEqual((Resources.Message_MatchJoinError, true, (object)_page),
                (_alert.Message, _page.IsEnabled, _frame.Content));
        }

        [TestMethod]
        public void JoinPendingMatch_WhenPreparationExpired_ClosesLobbyAndShowsSpecificNotice()
        {
            var fault = new FaultException<MatchFault>(new MatchFault { ErrorCode = ErrorCodes.PreparationTimedOut });
            OpenLobby(host: false, join: (room, match) => Task.FromException<MatchSession>(fault));
            LobbyContext.RegisterMatchStarted(RoomCode, MatchId);

            DispatcherWait.Complete(_page.JoinPendingMatchAsync);
            WaitForNavigation();

            Assert.AreEqual((typeof(MainMenu), Resources.Message_PreparationTimedOut, 1),
                (_frame.Content.GetType(), _alert.Message, _closedConnections));
        }

        [TestMethod]
        public void JoinPendingMatch_WithNoMatchStartNotification_StaysInLobby()
        {
            OpenLobby(host: false, join: UnexpectedJoin);

            DispatcherWait.Complete(_page.JoinPendingMatchAsync);

            Assert.AreSame(_page, _frame.Content);
        }

        [TestMethod]
        public void JoinPendingMatch_AsHost_LeavesNotificationForGuest()
        {
            OpenLobby(join: UnexpectedJoin);
            LobbyContext.RegisterMatchStarted(RoomCode, MatchId);

            DispatcherWait.Complete(_page.JoinPendingMatchAsync);

            Assert.AreEqual(MatchId, LobbyContext.ConsumePendingMatchId(RoomCode));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void JoinPendingMatch_LateReplyForInactiveLobby_DoesNotOpenGame(bool sameRoom)
        {
            var pending = new TaskCompletionSource<MatchSession>();
            OpenLobby(host: false, join: (room, match) => pending.Task);
            LobbyContext.RegisterMatchStarted(RoomCode, MatchId);
            Task join = DispatcherWait.StartTask(_page.JoinPendingMatchAsync);

            if (sameRoom)
            {
                _loaded = false;
            }
            else
            {
                LobbyContext.GetLobby().RoomId = "XYZ123";
            }
            CompleteStart(pending, join);

            Assert.AreEqual(((object)_page, true), (_frame.Content, _page.IsEnabled));
        }

        [TestMethod]
        public void LeaveLobby_WhenServiceAccepts_ClosesCallbackAndReturnsToMenu()
        {
            OpenLobby(leave: () => Task.CompletedTask);

            DispatcherWait.Complete(_page.LeaveLobbyAsync);
            WaitForNavigation();

            Assert.AreEqual((typeof(MainMenu), 1, true), (_frame.Content.GetType(), _closedConnections, _page.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void LeaveLobby_WhenServiceFails_DisplaysErrorAndKeepsLobbyOpen(ViewServiceFailure failure)
        {
            Exception error = failure.CreateException<LobbyFault>();
            OpenLobby(leave: () => Task.FromException(error));

            DispatcherWait.Complete(_page.LeaveLobbyAsync);

            Assert.AreEqual((Resources.TextBlock_LeaveLobbyErrorMessage, (object)_page, 0, true),
                (_alert.Message, _frame.Content, _closedConnections, _page.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void LeaveLobby_WhenOnlyCallbackCleanupFails_StillReturnsToMenu(ViewServiceFailure failure)
        {
            Exception error = failure.CreateException<LobbyFault>();
            OpenLobby(leave: () => Task.CompletedTask, close: () => throw error);

            DispatcherWait.Complete(_page.LeaveLobbyAsync);
            WaitForNavigation();

            Assert.AreEqual((typeof(MainMenu), (string)null), (_frame.Content.GetType(), _alert.Message));
        }

        [TestMethod]
        [DataRow(true, true, 1)]
        [DataRow(true, false, 0)]
        [DataRow(false, true, 0)]
        public void KickClick_RequiresHostAndConfirmation(bool host, bool confirm, int expectedCalls)
        {
            int calls = 0;
            Task Kick()
            {
                calls++;
                return Task.CompletedTask;
            }
            OpenLobby(host: host, kick: Kick, confirm: () => confirm);

            WpfViewInput.Click(_page.buttonKick);

            Assert.AreEqual(expectedCalls, calls);
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void KickGuest_WhenRequestFails_ShowsErrorAndRestoresKickButton(ViewServiceFailure failure)
        {
            Exception error = failure.CreateException<LobbyFault>();
            OpenLobby(kick: () => Task.FromException(error), confirm: () => true);

            DispatcherWait.Complete(_page.ConfirmKickGuestAsync);

            Assert.AreEqual((Resources.Message_LobbyKickError, true), (_alert.Message, _page.buttonKick.IsEnabled));
        }

        [TestMethod]
        public void KickGuest_WhileRequestIsPending_SuppressesSecondConfirmation()
        {
            var pending = new TaskCompletionSource<bool>();
            int confirmations = 0;
            bool Confirm()
            {
                confirmations++;
                return true;
            }
            OpenLobby(kick: () => pending.Task, confirm: Confirm);
            Task kick = DispatcherWait.StartTask(_page.ConfirmKickGuestAsync);

            DispatcherWait.Complete(_page.ConfirmKickGuestAsync);
            pending.SetResult(true);
            DispatcherWait.Until(() => kick.IsCompleted);
            kick.GetAwaiter().GetResult();

            Assert.AreEqual(1, confirmations);
        }

        [TestMethod]
        [DataRow(LobbyCloseReason.HostLeft, nameof(Resources.TextBlock_LobbyClosedMessage))]
        [DataRow(LobbyCloseReason.PlayerKicked, nameof(Resources.TextBlock_LobbyKickedMessage))]
        [DataRow(LobbyCloseReason.PreparationTimedOut, nameof(Resources.Message_PreparationTimedOut))]
        public void HandleLobbyClosed_ReturnsToMenuAndExplainsReasonOnlyOnce(LobbyCloseReason reason, string messageKey)
        {
            OpenLobby(host: false);

            DispatcherWait.Complete(() => _page.HandleLobbyClosedAsync(reason));
            WaitForNavigation();
            DispatcherWait.Complete(() => _page.HandleLobbyClosedAsync(reason));

            string expectedMessage = Resources.ResourceManager.GetString(messageKey, Resources.Culture);
            Assert.AreEqual((typeof(MainMenu), expectedMessage, AlertType.Normal, 1),
                (_frame.Content.GetType(), _alert.Message, _alert.Type, _closedConnections));
        }

        private void OpenLobby(bool host = true, bool hasGuest = true, Func<Task<MatchSession>> start = null,
            Func<string, string, Task<MatchSession>> join = null, Func<Task> leave = null,
            Func<Task> kick = null, Func<bool> confirm = null, Action close = null)
        {
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = host ? HostId : GuestId });
            LobbyContext.SaveLobby(new LobbyData
            {
                RoomId = RoomCode,
                HostPlayerId = HostId,
                HostUsername = "Rosa",
                GuestPlayerId = hasGuest ? GuestId : 0,
                GuestUsername = hasGuest ? "Alex" : string.Empty
            });
            _page = new LobbyPage(close ?? CloseCallback, start, join, leave, kick, () => _loaded,
                confirm, () => _owner, RecordAlert);
            WpfViewInput.Navigate(_frame, _page);
            _page.RenderPlayers();
        }

        private void WaitForNavigation()
        {
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));
        }

        private void CloseCallback()
        {
            Interlocked.Increment(ref _closedConnections);
        }

        private void RecordAlert(string title, string message, AlertType alertType, Window owner)
        {
            _alert = (title, message, alertType);
        }

        private static void CompleteStart(TaskCompletionSource<MatchSession> pending, Task operation)
        {
            pending.SetResult(CreateMatch());
            DispatcherWait.Until(() => operation.IsCompleted);
            operation.GetAwaiter().GetResult();
        }

        private static MatchSession CreateMatch()
        {
            return new MatchSession { RoomId = RoomCode, MatchId = MatchId, HostPlayerId = HostId, GuestPlayerId = GuestId };
        }

        private static Task<MatchSession> UnexpectedStart()
        {
            throw new InvalidOperationException("The host should not start a match without a guest.");
        }

        private static Task<MatchSession> UnexpectedJoin(string roomId, string matchId)
        {
            throw new InvalidOperationException("The guest should not join a match without its start notification.");
        }

        private static Exception EntryFailure(MatchEntryFailure failure)
        {
            switch (failure)
            {
                case MatchEntryFailure.MissingSession:
                    return new NullReferenceException("The local session was cleared.");
                case MatchEntryFailure.ServiceFault:
                    return ViewServiceFailure.ServiceFault.CreateException<MatchFault>();
                case MatchEntryFailure.ConnectionLost:
                    return ViewServiceFailure.ConnectionLost.CreateException<MatchFault>();
                case MatchEntryFailure.Timeout:
                    return ViewServiceFailure.Timeout.CreateException<MatchFault>();
                default:
                    throw new ArgumentOutOfRangeException(nameof(failure));
            }
        }
    }
}
