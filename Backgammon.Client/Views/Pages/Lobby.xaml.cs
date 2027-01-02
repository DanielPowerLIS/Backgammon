using System;
using System.IO;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Friends;
using Backgammon.Client.Controllers.Invitations;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Match;
using Backgammon.Client.Controllers.Preinitiation;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.FriendReference;
using Backgammon.Client.InvitationReference;
using Backgammon.Client.LobbyReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Models;

using LobbyCloseReason = Backgammon.Client.PreinitiationReference.LobbyCloseReason;

namespace Backgammon.Client.Views.Pages
{
    public partial class Lobby : Page
    {
        private readonly LobbyController _lobbyController;
        private readonly FriendController _friendController;
        private readonly MatchController _matchController;
        private readonly Action _closePreinitiationConnection;
        private readonly Func<Task<MatchSession>> _startMatch;
        private readonly Func<string, string, Task<MatchSession>> _joinMatch;
        private readonly Func<Task> _leaveLobby;
        private readonly Func<Task> _kickGuest;
        private readonly Func<bool> _isLobbyLoaded;
        private readonly Func<bool> _confirmKick;
        private readonly Func<Window> _findOwner;
        private readonly Action<string, string, AlertType, Window> _showAlert;

        private bool _isLobbyClosed;
        private bool _isStartingMatch;
        private bool _isKickingGuest;
        private bool _isOpeningInviteDialog;
        private bool _isSendingInvitation;
        private Chat _chatWindow;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Lobby));

        internal Lobby(PreinitiationController preinitiationController)
            : this((preinitiationController ?? throw new ArgumentNullException(nameof(preinitiationController)))
                .CloseConnection)
        {
        }

        internal Lobby(Action closePreinitiationConnection, Func<Task<MatchSession>> startMatch = null,
            Func<string, string, Task<MatchSession>> joinMatch = null, Func<Task> leaveLobby = null,
            Func<Task> kickGuest = null, Func<bool> isLobbyLoaded = null, Func<bool> confirmKick = null,
            Func<Window> findOwner = null, Action<string, string, AlertType, Window> showAlert = null)
        {
            _closePreinitiationConnection =
                closePreinitiationConnection ?? throw new ArgumentNullException(nameof(closePreinitiationConnection));
            InitializeComponent();

            _lobbyController = new LobbyController();
            _friendController = new FriendController();
            _matchController = new MatchController();
            _startMatch = startMatch ?? _matchController.StartMatchAsync;
            _joinMatch = joinMatch ?? _matchController.JoinMatchAsync;
            _leaveLobby = leaveLobby ?? _lobbyController.LeaveLobbyAsync;
            _kickGuest = kickGuest ?? _lobbyController.KickGuestAsync;
            _isLobbyLoaded = isLobbyLoaded ?? (() => IsLoaded);
            _confirmKick = confirmKick ?? ShowKickConfirmation;
            _findOwner = findOwner ?? (() => Window.GetWindow(this));
            _showAlert = showAlert ?? ShowLobbyAlert;

            Loaded += OnPageLoaded;
            Unloaded += OnPageUnloaded;
        }


        private async void OnPageLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            _lobbyController.LobbyUpdated -= OnLobbyUpdated;
            _lobbyController.LobbyUpdated += OnLobbyUpdated;

            _lobbyController.LobbyClosed -= OnLobbyClosed;
            _lobbyController.LobbyClosed += OnLobbyClosed;

            _lobbyController.StartListening();

            RefreshPlayers();
            await JoinPendingMatchAsync();
        }

        private void OnPageUnloaded(object sender, RoutedEventArgs routedEventArgs)
        {
            _lobbyController.StopListening();

            _lobbyController.LobbyUpdated -= OnLobbyUpdated;
            _lobbyController.LobbyClosed -= OnLobbyClosed;
        }

        private async void OnLobbyUpdated()
        {
            bool hasThreadAccess = Dispatcher.CheckAccess();

            if (!hasThreadAccess)
            {
                var refreshAction = new Action(OnLobbyUpdated);

                await Dispatcher.BeginInvoke(refreshAction);
                return;
            }

            RefreshPlayers();
            await JoinPendingMatchAsync();
        }

        private void RefreshPlayers()
        {
            if (!_isLobbyLoaded() || _isLobbyClosed)
            {
                return;
            }

            RenderPlayers();
        }

        internal void RenderPlayers()
        {
            string hostUsername = _lobbyController.GetHostUsername();
            string guestUsername = _lobbyController.GetGuestUsername();
            string roomCode = _lobbyController.GetRoomCode();

            textBlockHostUsername.Text = hostUsername;
            textBlockGuestUsername.Text = guestUsername;
            textBlockRoomCode.Text = roomCode;
            byte[] hostAvatar = _lobbyController.GetHostAvatarBytes();
            byte[] guestAvatar = _lobbyController.GetGuestAvatarBytes();

            SetAvatar(imageHost, hostAvatar);
            SetAvatar(imageGuest, guestAvatar);

            bool isLobbyHost = _matchController.IsLobbyHost();
            bool hasGuest = !string.IsNullOrWhiteSpace(guestUsername);
            bool isRegistered = !PlayerSessionContext.GetSession().IsGuest;

            buttonPlay.Visibility = Visibility.Collapsed;
            buttonKick.Visibility = Visibility.Collapsed;
            buttonInviteFriend.Visibility = Visibility.Collapsed;

            if (isLobbyHost && !hasGuest && isRegistered)
            {
                buttonInviteFriend.Visibility = Visibility.Visible;
            }

            if (isLobbyHost && hasGuest)
            {
                buttonPlay.Visibility = Visibility.Visible;

                if (hasGuest)
                {
                    buttonKick.Visibility = Visibility.Visible;
                }
            }

            buttonPlay.IsEnabled = _matchController.CanStartMatch() && !_isStartingMatch;
            buttonKick.IsEnabled = hasGuest && !_isKickingGuest;
        }

        private bool CanInviteFriend()
        {
            bool canInvite = false;

            if (IsLoaded && !_isLobbyClosed)
            {
                bool isHost = _matchController.IsLobbyHost();
                bool isRegistered = !PlayerSessionContext.GetSession().IsGuest;
                bool hasSpace = string.IsNullOrWhiteSpace(_lobbyController.GetGuestUsername());

                canInvite = isHost && isRegistered && hasSpace;
            }

            return canInvite;
        }

        private async void OnInviteFriendClick(object sender, RoutedEventArgs eventArgs)
        {
            if (_isOpeningInviteDialog || !CanInviteFriend())
            {
                return;
            }

            _isOpeningInviteDialog = true;
            buttonInviteFriend.IsEnabled = false;

            try
            {
                await OpenInviteDialogAsync();
            }
            finally
            {
                _isOpeningInviteDialog = false;
                buttonInviteFriend.IsEnabled = true;
            }
        }

        private async Task OpenInviteDialogAsync()
        {
            try
            {
                Friend[] friends = await _friendController.GetFriendsAsync();

                if (!IsLoaded || _isLobbyClosed)
                {
                    return;
                }

                if (friends == null || !CanInviteFriend())
                {
                    ShowInvitationError();
                    return;
                }

                var dialog = new InviteFriendDialog(friends);
                dialog.Owner = Window.GetWindow(this);

                bool selected = dialog.ShowDialog() == true;

                if (selected)
                {
                    await SendInvitationAsync(dialog.SelectedAccountId);
                }
            }
            catch (FaultException<FriendFault>)
            {
                ShowInvitationError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented loading friends for an invitation.");
                ShowInvitationError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Loading friends for an invitation exceeded the time limit.");
                ShowInvitationError();
            }
        }

        private async Task SendInvitationAsync(int friendAccountId)
        {
            if (_isSendingInvitation)
            {
                return;
            }

            if (!CanInviteFriend() || friendAccountId <= 0)
            {
                ShowInvitationError();
                return;
            }

            _isSendingInvitation = true;
            string roomId = _lobbyController.GetRoomCode();
            var controller = new InvitationController();

            try
            {
                await controller.SendInvitationAsync(roomId, friendAccountId);
            }
            catch (FaultException<InvitationFault>)
            {
                ShowInvitationError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented sending the lobby invitation.");
                ShowInvitationError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException,
                    "Sending the lobby invitation exceeded the time limit.");
                ShowInvitationError();
            }
            finally
            {
                await CloseInvitationClientAsync(controller);
                _isSendingInvitation = false;
            }
        }

        private async Task CloseInvitationClientAsync(InvitationController controller)
        {
            try
            {
                await Task.Run(controller.CloseAsync);
            }
            catch (FaultException<InvitationFault>)
            {
                // Service rejections do not describe a local channel failure.
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    communicationException, "The invitation channel could not close normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException, "Closing the invitation channel exceeded the time limit.");
            }
        }

        private void ShowInvitationError()
        {
            var dialog = new AlertDialog(
                Properties.Resources.Title_LobbyInvitationError,
                Properties.Resources.Message_LobbyInvitationError,
                AlertType.Error);

            dialog.Owner = Window.GetWindow(this);
            dialog.ShowDialog();
        }

        private async Task ClosePreinitiationConnectionAsync()
        {
            try
            {
                await Task.Run(_closePreinitiationConnection);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogWarning(
                    communicationException, "The lobby callback connection could not close normally.");
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogWarning(
                    timeoutException, "Closing the lobby callback connection exceeded the time limit.");
            }
        }

        internal async Task JoinPendingMatchAsync()
        {
            if (!_isLobbyLoaded() || _isLobbyClosed || _isStartingMatch || _matchController.IsLobbyHost())
            {
                return;
            }

            string roomId = _lobbyController.GetRoomCode();

            string matchId = LobbyContext.ConsumePendingMatchId(roomId);

            if (string.IsNullOrWhiteSpace(matchId))
            {
                return;
            }

            _isStartingMatch = true;
            IsEnabled = false;

            try
            {
                await OpenGuestMatchAsync(roomId, matchId);
            }
            finally
            {
                _isStartingMatch = false;
                IsEnabled = true;
            }
        }

        private async Task OpenGuestMatchAsync(string roomId, string matchId)
        {
            try
            {
                MatchSession matchSession = await _joinMatch(roomId, matchId);

                if (!_isLobbyLoaded() || _isLobbyClosed || _lobbyController.GetRoomCode() != roomId)
                {
                    return;
                }

                CloseChatWindow();
                IsEnabled = true;
                NavigationService.Navigate(new GamePage(matchSession, this));
            }
            catch (FaultException<MatchFault> matchException)
            {
                if (matchException.Detail?.ErrorCode == ErrorCodes.PreparationTimedOut)
                {
                    await HandleLobbyClosedAsync(LobbyCloseReason.PreparationTimedOut);
                }
                else
                {
                    ShowMatchEntryError(isHost: false);
                }
            }
            catch (NullReferenceException exception)
            {
                ApplicationLogger.LogError(exception, "The player session or lobby is unavailable.");
                ShowMatchEntryError(isHost: false);
            }
            catch (CommunicationException exception)
            {
                ApplicationLogger.LogError(exception, "The request to join the match failed.");
                ShowMatchEntryError(isHost: false);
            }
            catch (TimeoutException exception)
            {
                ApplicationLogger.LogError(exception, "Joining the match timed out.");
                ShowMatchEntryError(isHost: false);
            }
        }

        private async void OnPlay(object sender, RoutedEventArgs routedEventArgs)
        {
            await StartMatchAsync();
        }

        internal async Task StartMatchAsync()
        {
            if (_isStartingMatch || _isLobbyClosed || !buttonPlay.IsEnabled)
            {
                return;
            }

            _isStartingMatch = true;
            IsEnabled = false;

            try
            {
                MatchSession matchSession = await _startMatch();
                if (_isLobbyClosed || !_isLobbyLoaded())
                {
                    return;
                }

                CloseChatWindow();
                IsEnabled = true;
                NavigationService.Navigate(new GamePage(matchSession, this));
            }
            catch (NullReferenceException nullReferenceException)
            {
                ApplicationLogger.LogError(
                    nullReferenceException, "The player session or lobby is unavailable for starting a match.");
                ShowMatchEntryError(isHost: true);
            }
            catch (FaultException<MatchFault>)
            {
                ShowMatchEntryError(isHost: true);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException, "The request to initialize the match failed.");

                ShowMatchEntryError(isHost: true);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "Initializing the match exceeded the time limit.");

                ShowMatchEntryError(isHost: true);
            }
            finally
            {
                _isStartingMatch = false;
                IsEnabled = true;
                RefreshPlayers();
            }
        }

        private void ShowMatchEntryError(bool isHost)
        {
            Window owner = _findOwner();
            if (_isLobbyClosed || !_isLobbyLoaded() || owner == null)
            {
                return;
            }

            string title = isHost
                ? Properties.Resources.Title_MatchStartError
                : Properties.Resources.Title_MatchJoinError;
            string message = isHost
                ? Properties.Resources.Message_MatchStartError
                : Properties.Resources.Message_MatchJoinError;
            _showAlert(title, message, AlertType.Error, owner);
        }

        private async void OnLeaveLobby(object sender, RoutedEventArgs routedEventArgs)
        {
            await LeaveLobbyAsync();
        }

        internal async Task LeaveLobbyAsync()
        {
            IsEnabled = false;

            try
            {
                await _leaveLobby();

                _isLobbyClosed = true;
                _lobbyController.StopListening();

                CloseChatWindow();

                await ClosePreinitiationConnectionAsync();

                IsEnabled = true;
                NavigationService.Navigate(new MainMenu());
            }
            catch (FaultException<LobbyFault>)
            {
                ShowLeaveLobbyError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented lobby departure from completing.");

                ShowLeaveLobbyError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The lobby departure request exceeded the time limit.");

                ShowLeaveLobbyError();
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async void OnLobbyClosed(LobbyCloseReason reason)
        {
            if (!Dispatcher.CheckAccess())
            {
                var closeAction = new Func<LobbyCloseReason, Task>(HandleLobbyClosedAsync);

                var closeOperation = Dispatcher.BeginInvoke(closeAction, reason);

                await closeOperation;

                Task closeTask = (Task)closeOperation.Result;

                await closeTask;
                return;
            }

            await HandleLobbyClosedAsync(reason);
        }

        internal async Task HandleLobbyClosedAsync(LobbyCloseReason reason)
        {
            if (_isLobbyClosed || !_isLobbyLoaded())
            {
                return;
            }

            _isLobbyClosed = true;
            IsEnabled = false;

            Window owner = _findOwner();

            _lobbyController.StopListening();

            CloseChatWindow();

            _lobbyController.ClearLobby();

            await ClosePreinitiationConnectionAsync();

            IsEnabled = true;
            NavigationService.Navigate(new MainMenu());

            ShowLobbyClosedMessage(reason, owner);
        }

        private void CloseChatWindow()
        {
            if (_chatWindow == null)
            {
                return;
            }

            if (_chatWindow.IsVisible)
            {
                _chatWindow.Close();
            }
        }

        private void ShowLobbyClosedMessage(LobbyCloseReason reason, Window owner)
        {
            (string title, string message) = GetLobbyClosedMessage(reason);
            _showAlert(title, message, AlertType.Normal, owner);
        }

        internal static (string Title, string Message) GetLobbyClosedMessage(LobbyCloseReason reason)
        {
            string title = Properties.Resources.TextBlock_LobbyClosedTitle;
            string message = Properties.Resources.TextBlock_LobbyClosedMessage;

            if (reason == LobbyCloseReason.PlayerKicked)
            {
                title = Properties.Resources.TextBlock_LobbyKickedTitle;
                message = Properties.Resources.TextBlock_LobbyKickedMessage;
            }
            else if (reason == LobbyCloseReason.PreparationTimedOut)
            {
                title = Properties.Resources.Title_PreparationTimedOut;
                message = Properties.Resources.Message_PreparationTimedOut;
            }

            return (title, message);
        }

        private async void OnKickPlayer(object sender, RoutedEventArgs routedEventArgs)
        {
            await ConfirmKickGuestAsync();
        }

        internal async Task ConfirmKickGuestAsync()
        {
            if (_isKickingGuest || !_matchController.IsLobbyHost())
            {
                return;
            }

            if (_confirmKick())
            {
                await KickGuestAsync();
            }
        }

        private bool ShowKickConfirmation()
        {
            var confirmation = new ConfirmationDialog(
                Properties.Resources.Title_LobbyKickConfirmation,
                Properties.Resources.Message_LobbyKickConfirmation);

            confirmation.UseDangerStyle();
            return confirmation.ShowOver(_findOwner());
        }

        private async Task KickGuestAsync()
        {
            _isKickingGuest = true;
            buttonKick.IsEnabled = false;

            try
            {
                await _kickGuest();
            }
            catch (FaultException<LobbyFault>)
            {
                ShowKickError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented guest removal.");

                ShowKickError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The guest removal request exceeded the time limit.");

                ShowKickError();
            }
            finally
            {
                _isKickingGuest = false;
                RefreshPlayers();
            }
        }

        private void ShowKickError()
        {
            _showAlert(
                Properties.Resources.Title_LobbyKickError,
                Properties.Resources.Message_LobbyKickError,
                AlertType.Error, _findOwner());
        }

        private void SetAvatar(Image image, byte[] avatarBytes)
        {
            if (avatarBytes.Length == 0)
            {
                image.Source = null;
            }
            else
            {
                MemoryStream stream = new MemoryStream(avatarBytes);

                try
                {
                    BitmapImage avatar = new BitmapImage();
                    avatar.BeginInit();
                    avatar.CacheOption = BitmapCacheOption.OnLoad;
                    avatar.StreamSource = stream;
                    avatar.EndInit();
                    avatar.Freeze();

                    image.Source = avatar;
                }
                catch (NotSupportedException decodingException)
                {
                    ApplicationLogger.LogWarning(
                        decodingException, "The lobby avatar could not be decoded on the client.");

                    image.Source = null;
                }
                finally
                {
                    stream.Dispose();
                }
            }
        }

        private void OnOpenChat(object sender, RoutedEventArgs routedEventArgs)
        {
            _chatWindow = new Chat
            {
                Owner = Window.GetWindow(this)
            };

            _chatWindow.ShowDialog();

            _chatWindow = null;
        }

        private void ShowLeaveLobbyError()
        {
            _showAlert(
                Properties.Resources.TextBlock_LeaveLobbyErrorTitle,
                Properties.Resources.TextBlock_LeaveLobbyErrorMessage,
                AlertType.Error, _findOwner());
        }

        private static void ShowLobbyAlert(string title, string message, AlertType alertType, Window owner)
        {
            var alertDialog = new AlertDialog(title, message, alertType)
            {
                Owner = owner
            };

            alertDialog.ShowDialog();
        }
    }
}
