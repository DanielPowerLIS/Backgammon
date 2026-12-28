using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class LobbyEntryTests
    {
        private const string RoomCode = "ABC123";
        private Frame _frame;
        private Preinitiation _page;
        private (string Title, string Message) _alert;

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            _frame = new Frame();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void CreateClick_OpensLobbyOnlyWhenServiceCreatesIt(bool created)
        {
            OpenPage(create: () => created);
            Type expectedPage = created ? typeof(LobbyPage) : typeof(Preinitiation);

            WpfViewInput.Click(_page.buttonCreateLobby);
            if (created)
            {
                WaitForNavigation();
            }

            Assert.AreEqual(expectedPage, _frame.Content.GetType());
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void CreateClick_WhenServiceFails_ShowsLobbyCreationAlert(ViewServiceFailure failure)
        {
            OpenPage(create: () => throw failure.CreateException<PreinitiationFault>());

            WpfViewInput.Click(_page.buttonCreateLobby);

            Assert.AreEqual((Resources.TextBlock_LobbyStartErrorTitle, Resources.TextBlock_LobbyStartErrorMessage), _alert);
        }

        [TestMethod]
        public void CreateClick_WhenPlayerSessionIsMissing_ReportsCreationFailure()
        {
            OpenPage(create: () => throw new NullReferenceException());

            WpfViewInput.Click(_page.buttonCreateLobby);

            Assert.AreEqual(Resources.TextBlock_LobbyStartErrorMessage, _alert.Message);
        }

        [TestMethod]
        public void JoinConfirmedLobby_WhileJoinIsPending_BlocksOtherPageActions()
        {
            var pending = new TaskCompletionSource<InputValidationResult>();
            OpenPage(join: _ => pending.Task);

            Task join = DispatcherWait.StartTask(() => _page.JoinConfirmedLobbyAsync(RoomCode));
            bool enabledWhilePending = _page.IsEnabled;
            pending.SetResult(new InputValidationResult { IsValid = true });
            DispatcherWait.Until(() => join.IsCompleted);
            join.GetAwaiter().GetResult();

            Assert.IsFalse(enabledWhilePending);
        }

        [TestMethod]
        public void JoinConfirmedLobby_WhenAccepted_ForwardsCodeAndNavigatesWithPageEnabled()
        {
            string submittedCode = null;
            Task<InputValidationResult> Join(string roomCode)
            {
                submittedCode = roomCode;
                return Task.FromResult(new InputValidationResult { IsValid = true });
            }
            OpenPage(join: Join);
            bool? enabledDuringNavigation = null;
            _frame.Navigating += (sender, args) => enabledDuringNavigation = _page.IsEnabled;

            JoinRoom();
            WaitForNavigation();

            Assert.AreEqual((RoomCode, typeof(LobbyPage), (bool?)true),
                (submittedCode, _frame.Content.GetType(), enabledDuringNavigation));
        }

        [TestMethod]
        public void JoinConfirmedLobby_WhenValidationRejectsCode_ShowsMessageAndAllowsRetry()
        {
            var result = new InputValidationResult { IsValid = false, ErrorCode = ErrorCodes.InvalidRoomCode };
            OpenPage(join: _ => Task.FromResult(result));

            JoinRoom();

            Assert.AreEqual((Resources.Message_JoinLobbyInvalidCode, true, (object)_page),
                (_alert.Message, _page.IsEnabled, _frame.Content));
        }

        [TestMethod]
        public void JoinConfirmedLobby_WhenServiceReportsMissingRoom_ShowsSpecificMessage()
        {
            var fault = new FaultException<PreinitiationFault>(
                new PreinitiationFault { ErrorCode = ErrorCodes.LobbyNotFound });
            OpenPage(join: _ => Task.FromException<InputValidationResult>(fault));

            JoinRoom();

            Assert.AreEqual((Resources.TextBlock_JoinLobbyTitle, Resources.Message_JoinLobbyNotFound), _alert);
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void JoinConfirmedLobby_WhenCommunicationFails_ShowsAlertAndAllowsRetry(ViewServiceFailure failure)
        {
            OpenPage(join: _ => Task.FromException<InputValidationResult>(failure.CreateException<PreinitiationFault>()));

            JoinRoom();

            Assert.AreEqual((Resources.Message_JoinLobbyCommunicationError, true, (object)_page),
                (_alert.Message, _page.IsEnabled, _frame.Content));
        }

        [TestMethod]
        public void JoinConfirmedLobby_WhenSessionIsMissing_ShowsSessionExpiredMessage()
        {
            var error = new NullReferenceException();
            OpenPage(join: _ => Task.FromException<InputValidationResult>(error));

            JoinRoom();

            Assert.AreEqual(Resources.Message_JoinLobbySessionExpired, _alert.Message);
        }

        private void OpenPage(Func<bool> create = null, Func<string, Task<InputValidationResult>> join = null)
        {
            _page = new Preinitiation(create, join, CreateLobbyPage, RecordAlert);
            WpfViewInput.Navigate(_frame, _page);
        }

        private void JoinRoom()
        {
            _page.JoinConfirmedLobbyAsync(RoomCode).GetAwaiter().GetResult();
        }

        private void WaitForNavigation()
        {
            DispatcherWait.Until(() => !ReferenceEquals(_frame.Content, _page));
        }

        private static LobbyPage CreateLobbyPage()
        {
            return new LobbyPage(LeaveLobby);
        }

        private static void LeaveLobby()
        {
        }

        private void RecordAlert(string title, string message)
        {
            _alert = (title, message);
        }
    }
}
