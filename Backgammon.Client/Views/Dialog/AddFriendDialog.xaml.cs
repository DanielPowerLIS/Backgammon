using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;

using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Friends;
using Backgammon.Client.FriendReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Dialog
{
    public partial class AddFriendDialog : Window
    {
        private readonly FriendController _friendController = new FriendController();

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(AddFriendDialog));

        public AddFriendDialog()
        {
            InitializeComponent();
        }

        public bool ShowFor(Window owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            Owner = owner;
            return ShowDialog() == true;
        }

        private async void OnAddByEmailClick(object sender, RoutedEventArgs eventArgs)
        {
            await SendFriendRequestAsync(true);
        }

        private async void OnAddByCodeClick(object sender, RoutedEventArgs eventArgs)
        {
            await SendFriendRequestAsync(false);
        }

        private async Task SendFriendRequestAsync(bool byEmail)
        {
            string identifier = textBoxSearchValue.Text.Trim();

            if (string.IsNullOrWhiteSpace(identifier))
            {
                textBlockRequiredMessage.Visibility = Visibility.Visible;
                return;
            }

            textBlockRequiredMessage.Visibility = Visibility.Hidden;
            buttonAddByEmail.IsEnabled = false;
            buttonAddByCode.IsEnabled = false;

            try
            {
                await _friendController.SendFriendRequestAsync(identifier, byEmail);
                DialogResult = true;
            }
            catch (FaultException<FriendFault> friendException)
            {
                ShowSendError(GetSendErrorMessage(friendException.Detail?.ErrorCode));
            }
            catch (FaultException)
            {
                ShowSendError(Properties.Resources.TextBlock_FriendRequestSendErrorMessage);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException, "A communication failure prevented the friend request.");

                ShowSendError(Properties.Resources.Message_FriendRequestCommunicationError);
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The friend request exceeded the time limit.");

                ShowSendError(Properties.Resources.Message_FriendRequestTimeout);
            }
            finally
            {
                buttonAddByEmail.IsEnabled = true;
                buttonAddByCode.IsEnabled = true;
            }
        }

        internal static string GetSendErrorMessage(string errorCode)
        {
            string message = Properties.Resources.TextBlock_FriendRequestSendErrorMessage;
            switch (errorCode)
            {
                case ErrorCodes.InvalidInput:
                    message = Properties.Resources.Message_FriendRequestInvalidInput;
                    break;
                case ErrorCodes.FriendRecipientNotFound:
                    message = Properties.Resources.Message_FriendRequestRecipientNotFound;
                    break;
                case ErrorCodes.CannotAddSelf:
                    message = Properties.Resources.Message_FriendRequestToSelf;
                    break;
                case ErrorCodes.AlreadyFriends:
                    message = Properties.Resources.Message_FriendRequestAlreadyFriends;
                    break;
                case ErrorCodes.FriendRequestAlreadyPending:
                    message = Properties.Resources.Message_FriendRequestAlreadyPending;
                    break;
                case ErrorCodes.SessionExpired:
                    message = Properties.Resources.Message_FriendRequestSessionExpired;
                    break;
                case ErrorCodes.ServiceUnavailable:
                    message = Properties.Resources.Message_FriendRequestServiceUnavailable;
                    break;
            }
            return message;
        }

        private void ShowSendError(string message)
        {
            var dialog = new AlertDialog(
                Properties.Resources.TextBlock_FriendRequestSendErrorTitle,
                message,
                AlertType.Error);

            dialog.Owner = this;
            dialog.ShowDialog();
        }

    }
}
