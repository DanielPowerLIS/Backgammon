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
        private readonly PreinitiationController _preinitiationController;
        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(Preinitiation));

        public Preinitiation()
        {
            InitializeComponent();
            _preinitiationController = new PreinitiationController();
        }

        private void OnCreateLobbyClick(object sender, RoutedEventArgs eventArgs)
        {
            try
            {
                bool lobbyCreated = _preinitiationController.CreateLobby();

                if (lobbyCreated)
                {
                    NavigationService.Navigate(new Lobby(_preinitiationController));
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

            IsEnabled = false;
            try
            {
                await JoinLobbyAsync(joinLobbyDialog.RoomCode);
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
            InputValidationResult validationResult = await _preinitiationController.JoinLobbyAsync(roomCode);

            if (!validationResult.IsValid)
            {
                ShowJoinMessage(GetJoinErrorMessage(validationResult.ErrorCode));
                return;
            }

            IsEnabled = true;
            NavigationService.Navigate(new Lobby(_preinitiationController));
        }

        private void ShowLobbyCreationError()
        {
            var alertDialog = new AlertDialog(Properties.Resources.TextBlock_LobbyStartErrorTitle,
                Properties.Resources.TextBlock_LobbyStartErrorMessage,
                AlertType.Error)
            {
                Owner = Window.GetWindow(this)
            };

            alertDialog.ShowDialog();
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
            var dialog = new AlertDialog(
                Properties.Resources.TextBlock_JoinLobbyTitle,
                message,
                AlertType.Error);

            dialog.Owner = Window.GetWindow(this);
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
