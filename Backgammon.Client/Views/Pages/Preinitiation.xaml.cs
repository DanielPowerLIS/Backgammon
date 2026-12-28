using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Data;
using Backgammon.Client.Controllers.Preinitiation;
using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class Preinitiation : Page
    {
        private readonly Func<bool> _createLobby;
        private readonly Func<string, Task<InputValidationResult>> _joinLobby;
        private readonly Func<Lobby> _openLobby;
        private readonly Action<string, string> _showAlert;
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Preinitiation));

        public Preinitiation()
            : this(new PreinitiationController())
        {
        }

        private Preinitiation(PreinitiationController controller)
            : this(controller.CreateLobby, controller.JoinLobbyAsync, () => new Lobby(controller))
        {
        }

        internal Preinitiation(Func<bool> createLobby, Func<string, Task<InputValidationResult>> joinLobby,
            Func<Lobby> openLobby, Action<string, string> showAlert = null)
        {
            InitializeComponent();
            _createLobby = createLobby;
            _joinLobby = joinLobby;
            _openLobby = openLobby;
            _showAlert = showAlert ?? ShowLobbyAlert;
        }

        private void OnCreateLobbyClick(object sender, RoutedEventArgs eventArgs)
        {
            try
            {
                bool lobbyCreated = _createLobby();

                if (lobbyCreated)
                {
                    NavigationService.Navigate(_openLobby());
                }
            }
            catch (FaultException<PreinitiationFault>)
            {
                ShowLobbyCreationError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "The lobby creation request failed.");

                ShowLobbyCreationError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The lobby creation request exceeded the time limit.");

                ShowLobbyCreationError();
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogError(
                    sessionException,
                    "A player session was unavailable while creating the lobby.");

                ShowLobbyCreationError();
            }
        }

        private async void OnJoinClick(object sender, RoutedEventArgs eventArgs)
        {
            var joinLobbyDialog = new JoinLobbyDialog
            {
                Owner = Window.GetWindow(this)
            };

            joinLobbyDialog.ShowDialog();
            bool confirmed = joinLobbyDialog.IsConfirmed;

            if (!confirmed)
            {
                return;
            }

            await JoinConfirmedLobbyAsync(joinLobbyDialog.RoomCode);
        }

        internal async Task JoinConfirmedLobbyAsync(string roomCode)
        {
            IsEnabled = false;
            try
            {
                await JoinLobbyAsync(roomCode);
            }
            finally
            {
                IsEnabled = true;
            }
        }

        private async Task JoinLobbyAsync(string roomCode)
        {
            try
            {
                await CompleteJoinLobbyAsync(roomCode);
            }
            catch (FaultException<PreinitiationFault> lobbyException)
            {
                ShowJoinMessage(GetJoinErrorMessage(lobbyException.Detail?.ErrorCode));
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented the player from joining the lobby.");

                ShowJoinMessage(Properties.Resources.Message_JoinLobbyCommunicationError);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException,
                    "The lobby join request exceeded the time limit.");

                ShowJoinMessage(Properties.Resources.Message_JoinLobbyCommunicationError);
            }
            catch (NullReferenceException sessionException)
            {
                ApplicationLogger.LogError(
                    sessionException,
                    "A player session was unavailable while joining the lobby.");

                ShowJoinMessage(Properties.Resources.Message_JoinLobbySessionExpired);
            }
        }

        private async Task CompleteJoinLobbyAsync(string roomCode)
        {
            InputValidationResult validationResult = await _joinLobby(roomCode);

            if (!validationResult.IsValid)
            {
                ShowJoinMessage(GetJoinErrorMessage(validationResult.ErrorCode));
                return;
            }

            IsEnabled = true;
            NavigationService.Navigate(_openLobby());
        }

        private void ShowLobbyCreationError()
        {
            _showAlert(Properties.Resources.TextBlock_LobbyStartErrorTitle,
                Properties.Resources.TextBlock_LobbyStartErrorMessage);
        }

        internal static string GetJoinErrorMessage(string errorCode)
        {
            string message;
            switch (errorCode)
            {
                case ErrorCodes.InvalidRoomCode:
                    message = Properties.Resources.Message_JoinLobbyInvalidCode;
                    break;
                case ErrorCodes.LobbyNotFound:
                    message = Properties.Resources.Message_JoinLobbyNotFound;
                    break;
                case ErrorCodes.LobbyFull:
                    message = Properties.Resources.Message_JoinLobbyFull;
                    break;
                case ErrorCodes.HostCannotJoinAsGuest:
                    message = Properties.Resources.Message_JoinLobbyAsHost;
                    break;
                case ErrorCodes.SessionExpired:
                    message = Properties.Resources.Message_JoinLobbySessionExpired;
                    break;
                case ErrorCodes.ServiceUnavailable:
                    message = Properties.Resources.Message_JoinLobbyServiceUnavailable;
                    break;
                case ErrorCodes.PlayerKicked:
                    message = Properties.Resources.TextBlock_JoinLobbyKickedMessage;
                    break;
                default:
                    message = Properties.Resources.TextBlock_JoinLobbyErrorMessage;
                    break;
            }
            return message;
        }

        private void ShowJoinMessage(string message)
        {
            _showAlert(Properties.Resources.TextBlock_JoinLobbyTitle, message);
        }

        private void ShowLobbyAlert(string title, string message)
        {
            var dialog = new AlertDialog(title, message, AlertType.Error)
            {
                Owner = Window.GetWindow(this)
            };
            dialog.ShowDialog();
        }

        private void OnBackClick(object sender, RoutedEventArgs eventArgs)
        {
            if (NavigationService.CanGoBack) 
            { 
                NavigationService.GoBack();
            }
        }
    }
}
