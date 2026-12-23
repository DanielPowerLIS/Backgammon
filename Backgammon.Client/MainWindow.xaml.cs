using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Invitations;
using Backgammon.Client.Controllers.Preinitiation;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.InvitationReference;
using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Models;
using Backgammon.Client.Views.Pages;

using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client
{
    public partial class MainWindow : Window
    {
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(MainWindow));

        private InvitationController _invitationController;
        private InvitationWindow _invitationWindow;
        private int _sessionVersion;
        private bool _canReceiveInvitations;
        private bool _isAnsweringInvitation;
        private bool _gameWindowConfigured;
        private double _minWidthBeforeGame;
        private double _minHeightBeforeGame;
        private WindowState _windowStateBeforeGame;

        public MainWindow()
        {
            InitializeComponent();

            PlayerSessionContext.SessionSaved += OnSessionSaved;
            PlayerSessionContext.SessionCleared += OnSessionCleared;
            Closed += OnWindowClosed;

            MainFrame.Navigating += OnFrameNavigating;
            MainFrame.Navigated += OnFrameNavigated;
            MainFrame.Navigate(new Home());
        }

        private async void OnSessionSaved(PlayerSession session)
        {
            _sessionVersion++;
            int version = _sessionVersion;

            _canReceiveInvitations = false;
            HideInvitation();
            await CloseInvitationAsync();

            if (session.IsGuest || version != _sessionVersion)
            {
                return;
            }

            _canReceiveInvitations = true;
            var controller = new InvitationController();
            await RegisterInvitationAsync(controller, version);
        }

        private async Task RegisterInvitationAsync(InvitationController controller, int version)
        {
            try
            {
                controller.Callback.InvitationReceived += OnInvitationReceived;
                controller.Callback.InvitationClosed += OnInvitationClosed;
                await controller.RegisterAsync();

                if (version == _sessionVersion)
                {
                    _invitationController = controller;
                }
                else
                {
                    await CloseInvitationAsync(controller);
                }
            }
            catch (FaultException<InvitationFault> invitationException)
            {
                DisableInvitations(version);
                ApplicationLogger.LogWarning(
                    "Invitation registration was rejected. Code: {0}",
                    invitationException.Detail.ErrorCode);

                await CloseInvitationAsync(controller);
            }
            catch (CommunicationException communicationException)
            {
                DisableInvitations(version);
                ApplicationLogger.LogError(
                    communicationException,
                    "The invitation channel could not be registered.");

                await CloseInvitationAsync(controller);
            }
            catch (TimeoutException timeoutException)
            {
                DisableInvitations(version);
                ApplicationLogger.LogError(
                    timeoutException,
                    "Invitation registration exceeded the time limit.");

                await CloseInvitationAsync(controller);
            }
        }

        private async void OnSessionCleared()
        {
            _sessionVersion++;
            _canReceiveInvitations = false;
            HideInvitation();
            await CloseInvitationAsync();
        }

        private async void OnWindowClosed(object sender, EventArgs eventArgs)
        {
            PlayerSessionContext.SessionSaved -= OnSessionSaved;
            PlayerSessionContext.SessionCleared -= OnSessionCleared;

            _sessionVersion++;
            _canReceiveInvitations = false;
            HideInvitation();
            await CloseInvitationAsync();
        }

        private async Task CloseInvitationAsync()
        {
            InvitationController controller = _invitationController;
            _invitationController = null;

            if (controller != null)
            {
                await CloseInvitationAsync(controller);
            }
        }

        private async Task CloseInvitationAsync(InvitationController controller)
        {
            controller.Callback.InvitationReceived -= OnInvitationReceived;
            controller.Callback.InvitationClosed -= OnInvitationClosed;

            try
            {
                await controller.CloseAsync();
            }
            catch (FaultException<InvitationFault> invitationException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation unregister was rejected. Code: {0}",
                    invitationException.Detail.ErrorCode);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "The invitation channel could not be closed normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "Closing the invitation channel exceeded the time limit.");
            }
        }

        private void DisableInvitations(int version)
        {
            if (version == _sessionVersion)
            {
                _canReceiveInvitations = false;
                HideInvitation();
            }
        }

        private void OnInvitationReceived(Invitation invitation)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<Invitation>(OnInvitationReceived), invitation);
                return;
            }

            if (!_canReceiveInvitations || invitation == null)
            {
                return;
            }

            if (MainFrame.Content is LobbyPage || MainFrame.Content is GamePage ||
                invitation.ExpiresAtUtc <= DateTime.UtcNow)
            {
                return;
            }

            HideInvitation();

            ApplicationLogger.LogInformation("A lobby invitation was received. Opening the invitation window.");

            var window = new InvitationWindow(invitation)
            {
                Owner = this,
                Left = Left + 20,
                Top = Top + 80
            };

            window.Card.Accepted += OnInvitationAccepted;
            window.Card.Rejected += OnInvitationRejected;
            window.Card.Expired += OnInvitationExpired;

            _invitationWindow = window;
            window.Show();
        }

        private void OnInvitationClosed(string invitationId)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string>(OnInvitationClosed), invitationId);
                return;
            }

            if (_invitationWindow != null &&
                _invitationWindow.Card.InvitationId == invitationId)
            {
                HideInvitation();
            }
        }

        private void OnInvitationExpired(string invitationId)
        {
            if (_invitationWindow != null &&
                _invitationWindow.Card.InvitationId == invitationId)
            {
                HideInvitation();
            }
        }

        private void OnFrameNavigated(object sender, NavigationEventArgs eventArgs)
        {
            bool isGamePage = MainFrame.Content is GamePage;

            if (isGamePage && !_gameWindowConfigured)
            {
                _minWidthBeforeGame = MinWidth;
                _minHeightBeforeGame = MinHeight;
                _windowStateBeforeGame = WindowState;

                MinWidth = 1100;
                MinHeight = 650;
                WindowState = WindowState.Maximized;

                _gameWindowConfigured = true;
            }
            else if (!isGamePage && _gameWindowConfigured)
            {
                MinWidth = _minWidthBeforeGame;
                MinHeight = _minHeightBeforeGame;
                WindowState = _windowStateBeforeGame;

                _gameWindowConfigured = false;
            }

            if (MainFrame.Content is LobbyPage || MainFrame.Content is GamePage)
            {
                HideInvitation();
            }

            if (MainFrame.Content is LobbyPage || MainFrame.Content is GamePage || MainFrame.Content is MainMenu)
            {
                NavigationService navigation = MainFrame.NavigationService;

                while (navigation.CanGoBack)
                {
                    navigation.RemoveBackEntry();
                }
            }
        }

        private void HideInvitation()
        {
            InvitationWindow window = _invitationWindow;
            _invitationWindow = null;

            if (window != null)
            {
                window.Card.Accepted -= OnInvitationAccepted;
                window.Card.Rejected -= OnInvitationRejected;
                window.Card.Expired -= OnInvitationExpired;
                window.Close();
            }
        }

        private async void OnInvitationAccepted(string invitationId)
        {
            await AcceptInvitationAsync(invitationId);
        }

        private async void OnInvitationRejected(string invitationId)
        {
            await RejectInvitationAsync(invitationId);
        }

        private async Task AcceptInvitationAsync(string invitationId)
        {
            try
            {
                await AcceptAndJoinAsync(invitationId);
            }
            catch (FaultException<InvitationFault> invitationException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation acceptance was rejected. Code: {0}",
                    invitationException.Detail.ErrorCode);
                ShowInvitationError();
            }
            catch (FaultException<PreinitiationFault> lobbyException)
            {
                ApplicationLogger.LogWarning(
                    "Joining the invited lobby was rejected. Code: {0}",
                    lobbyException.Detail.ErrorCode);
                ShowInvitationError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the invitation from completing.");
                ShowInvitationError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "The invitation request exceeded the time limit.");
                ShowInvitationError();
            }
        }

        private async Task AcceptAndJoinAsync(string invitationId)
        {
            if (_isAnsweringInvitation)
            {
                return;
            }

            if (MainFrame.Content is Page activePage && !activePage.IsEnabled)
            {
                ShowInvitationError();
                return;
            }

            _isAnsweringInvitation = true;
            int version = _sessionVersion;
            InvitationController controller = _invitationController;
            HideInvitation();

            try
            {
                if (controller == null)
                {
                    ShowInvitationError();
                    return;
                }

                string roomId = await controller.AcceptInvitationAsync(invitationId);

                if (version == _sessionVersion)
                {
                    await JoinInvitedLobbyAsync(roomId);
                }
            }
            finally
            {
                _isAnsweringInvitation = false;
            }
        }

        private async Task JoinInvitedLobbyAsync(string roomId)
        {
            var controller = new PreinitiationController();
            bool enteredLobby = false;

            try
            {
                InputValidationResult result = await controller.JoinLobbyAsync(roomId);

                if (result.IsValid)
                {
                    enteredLobby = MainFrame.Navigate(new LobbyPage(controller));
                }

                if (!enteredLobby)
                {
                    ShowInvitationError();
                }
            }
            finally
            {
                if (!enteredLobby)
                {
                    await ClosePreinitiationConnectionAsync(controller);
                }
            }
        }

        private async Task ClosePreinitiationConnectionAsync(PreinitiationController controller)
        {
            try
            {
                await Task.Run(controller.CloseConnection);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "The invited lobby connection could not close normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Closing the invited lobby connection exceeded the time limit.");
            }
        }

        private async Task RejectInvitationAsync(string invitationId)
        {
            InvitationController controller = _invitationController;
            HideInvitation();

            if (controller == null)
            {
                return;
            }

            try
            {
                await controller.RejectInvitationAsync(invitationId);
            }
            catch (FaultException<InvitationFault> invitationException)
            {
                ApplicationLogger.LogWarning(
                    "Invitation rejection was rejected. Code: {0}",
                    invitationException.Detail.ErrorCode);
                ShowInvitationError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented invitation rejection.");
                ShowInvitationError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Invitation rejection exceeded the time limit.");
                ShowInvitationError();
            }
        }

        private void ShowInvitationError()
        {
            var dialog = new AlertDialog(
                Properties.Resources.Title_LobbyInvitationError,
                Properties.Resources.Message_LobbyInvitationError,
                AlertType.Error);

            dialog.Owner = this;
            dialog.ShowDialog();
        }

        private void OnFrameNavigating(
            object eventSender,
            NavigatingCancelEventArgs navigationArguments)
        {
            if (MainFrame.Content is Page activePage && !activePage.IsEnabled)
            {
                navigationArguments.Cancel = true;
            }

            bool isInLobbyOrMatch = MainFrame.Content is LobbyPage || MainFrame.Content is GamePage;
            bool isHistoryNavigation = navigationArguments.NavigationMode == NavigationMode.Back ||
                navigationArguments.NavigationMode == NavigationMode.Forward;

            if (isInLobbyOrMatch && isHistoryNavigation)
            {
                navigationArguments.Cancel = true;
            }
        }
    }
}
