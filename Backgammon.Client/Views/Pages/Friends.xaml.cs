using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Friends;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.FriendReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class Friends : Page
    {
        private readonly Func<string, Task<Friend[]>> _getFriends;
        private readonly Func<int, Task> _removeFriend;
        private readonly Action<string> _showFriendsError;
        private readonly Action _showFriendRemovalError;
        private readonly Func<string, string, bool> _confirmFriendRemoval;
        private static readonly IApplicationLogger ApplicationLogger = new Log4NetApplicationLogger(typeof(Friends));
        public Friends()
            : this(new FriendController())
        {
        }

        private Friends(FriendController controller)
            : this(controller.GetFriendsAsync, controller.RemoveFriendAsync)
        {
        }

        internal Friends(
            Func<string, Task<Friend[]>> getFriends,
            Func<int, Task> removeFriend,
            Action<string> showFriendsError = null,
            Action showFriendRemovalError = null,
            Func<string, string, bool> confirmFriendRemoval = null)
        {
            _getFriends = getFriends ?? throw new ArgumentNullException(nameof(getFriends));
            _removeFriend = removeFriend ?? throw new ArgumentNullException(nameof(removeFriend));
            _showFriendsError = showFriendsError ?? ShowFriendsError;
            _showFriendRemovalError = showFriendRemovalError ?? ShowFriendRemovalError;
            _confirmFriendRemoval = confirmFriendRemoval ?? ConfirmFriendRemoval;
            InitializeComponent();
            Loaded += OnFriendsLoaded;
        }

        private void OnBackClick(object sender, RoutedEventArgs routedEventArgs)
        {
            if (NavigationService.CanGoBack) 
            {
                NavigationService.GoBack();
            }
        }

        private void OnFriendRequest(object sender, RoutedEventArgs routedEventArgs)
        {
            FriendRequests friendRequestPage = new FriendRequests();

            NavigationService.Navigate(friendRequestPage);
        }

        private void OnAddFriend(object sender, RoutedEventArgs routedEventArgs)
        {
            Window owner = Window.GetWindow(this);
            var dialog = new AddFriendDialog();

            bool requestSent = dialog.ShowFor(owner);

            if (requestSent)
            {
                var confirmation = new AlertDialog(
                    Properties.Resources.TextBlock_FriendRequestSentTitle,
                    Properties.Resources.TextBlock_FriendRequestSentMessage,
                    AlertType.Normal);

                confirmation.Owner = owner;
                confirmation.ShowDialog();
            }
        }

        private async void OnFriendsLoaded(object sender, RoutedEventArgs eventArgs)
        {
            await LoadFriendsAsync();
        }

        internal async Task LoadFriendsAsync()
        {
            if (!PlayerSessionContext.TryGetSession(out PlayerSession session) ||
                string.IsNullOrWhiteSpace(session.SessionId))
            {
                ApplicationLogger.LogWarning("The friends list could not load because the local session is unavailable.");
                ReportFriendsError(ErrorCodes.SessionExpired);
                return;
            }

            try
            {
                Friend[] friends = await _getFriends(session.SessionId);
                listViewFriends.ItemsSource = friends;
            }
            catch (FaultException<FriendFault> friendException)
            {
                ReportFriendsError(friendException.Detail?.ErrorCode);
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(communicationException,
                    "A communication failure prevented the friends list from loading.");

                ReportFriendsError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(timeoutException, "The friends list request exceeded the time limit.");

                ReportFriendsError();
            }
        }

        private void OnViewFriendProfileClick(object sender, RoutedEventArgs eventArgs)
        {
            Button button = (Button)sender;
            Friend friend = (Friend)button.DataContext;

            if (friend.AccountId > 0)
            {
                var profilePage = new PlayerProfile(friend.AccountId, friend.Username);
                NavigationService.Navigate(profilePage);
            }
        }

        private async void OnRemoveFriendClick(object sender, RoutedEventArgs eventArgs)
        {
            Button button = (Button)sender;
            Friend friend = (Friend)button.DataContext;

            string message = string.Format(
                Properties.Resources.TextBlock_RemoveFriendConfirmationMessage,
                friend.Username);

            bool confirmed = _confirmFriendRemoval(Properties.Resources.Title_FriendRemoval, message);

            if (confirmed)
            {
                await RemoveFriendAsync(friend.AccountId);
            }
        }

        private bool ConfirmFriendRemoval(string title, string message)
        {
            var confirmation = new ConfirmationDialog(title, message);
            confirmation.UseDangerStyle();
            return confirmation.ShowOver(Window.GetWindow(this));
        }

        internal async Task RemoveFriendAsync(int friendAccountId)
        {
            listViewFriends.IsEnabled = false;

            try
            {
                await _removeFriend(friendAccountId);
                await LoadFriendsAsync();
            }
            catch (FaultException<FriendFault>)
            {
                _showFriendRemovalError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException, "A communication failure prevented friendship removal.");

                _showFriendRemovalError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "Friendship removal exceeded the time limit.");

                _showFriendRemovalError();
            }
            finally
            {
                listViewFriends.IsEnabled = true;
            }
        }

        private void ShowFriendRemovalError()
        {
            var dialog = new AlertDialog(
                Properties.Resources.TextBlock_FriendRemovalErrorTitle,
                Properties.Resources.TextBlock_FriendRemovalErrorMessage,
                AlertType.Error);

            dialog.Owner = Window.GetWindow(this);
            dialog.ShowDialog();
        }

        private static string GetFriendsLoadErrorMessage(string errorCode)
        {
            string message;
            switch (errorCode)
            {
                case ErrorCodes.SessionExpired:
                    message = Properties.Resources.Message_FriendsLoadSessionUnavailable;
                    break;
                case ErrorCodes.ServiceUnavailable:
                    message = Properties.Resources.Message_FriendRequestServiceUnavailable;
                    break;
                default:
                    message = Properties.Resources.TextBlock_FriendsRetrievalErrorMessage;
                    break;
            }
            return message;
        }

        private void ReportFriendsError(string errorCode = null)
        {
            _showFriendsError(GetFriendsLoadErrorMessage(errorCode));
        }

        private void ShowFriendsError(string message)
        {
            Window owner = Window.GetWindow(this);
            if (!IsLoaded || owner == null)
            {
                return;
            }

            var alertDialog = new AlertDialog(
                Properties.Resources.TextBlock_FriendsRetrievalErrorTitle,
                message,
                AlertType.Error);

            alertDialog.Owner = owner;
            alertDialog.ShowDialog();
        }
    }
}
