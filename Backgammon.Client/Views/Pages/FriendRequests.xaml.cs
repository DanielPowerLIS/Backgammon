using System;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.Controllers.Friends;
using Backgammon.Client.FriendReference;
using Backgammon.Client.Settings.Logging;
using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Views.Pages
{
    public partial class FriendRequests : Page
    {
        private readonly Func<Task<PendingFriendRequest[]>> _getFriendRequests;
        private readonly Func<int, Task> _acceptFriendRequest;
        private readonly Func<int, Task> _rejectFriendRequest;
        private readonly Action _showLoadError;
        private readonly Action _showUpdateError;
        private static readonly IApplicationLogger ApplicationLogger = 
            new Log4NetApplicationLogger(typeof(FriendRequests));
        public FriendRequests()
            : this(new FriendController())
        {
        }

        private FriendRequests(FriendController friendController)
            : this(friendController.GetFriendRequestsAsync,
                friendController.AcceptFriendRequestAsync, friendController.RejectFriendRequestAsync)
        {
        }

        internal FriendRequests(
            Func<Task<PendingFriendRequest[]>> getFriendRequests,
            Func<int, Task> acceptFriendRequest,
            Func<int, Task> rejectFriendRequest,
            Action showLoadError = null,
            Action showUpdateError = null)
        {
            _getFriendRequests = getFriendRequests ?? throw new ArgumentNullException(nameof(getFriendRequests));
            _acceptFriendRequest = acceptFriendRequest ?? throw new ArgumentNullException(nameof(acceptFriendRequest));
            _rejectFriendRequest = rejectFriendRequest ?? throw new ArgumentNullException(nameof(rejectFriendRequest));
            _showLoadError = showLoadError ?? ShowFriendRequestsError;
            _showUpdateError = showUpdateError ?? ShowFriendRequestUpdateError;
            InitializeComponent();

            Loaded += OnFriendRequestsLoaded;
        }

        private async void OnFriendRequestsLoaded(object sender, RoutedEventArgs eventArgs)
        {
            await LoadFriendRequestsAsync();
        }

        internal async Task LoadFriendRequestsAsync()
        {
            try
            {
                PendingFriendRequest[] friendRequests = await _getFriendRequests();
                listViewFriendRequests.ItemsSource = friendRequests;
            }
            catch (FaultException<FriendFault>)
            {
                _showLoadError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented the client from loading friend requests.");

                _showLoadError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The client timed out while requesting the friend requests list.");

                _showLoadError();
            }

        }

        private async void OnAcceptClick(object sender, RoutedEventArgs eventArgs)
        {
            Button button = (Button)sender;
            PendingFriendRequest friendRequest = (PendingFriendRequest)button.DataContext;

            await ProcessFriendRequestAsync(friendRequest.FriendRequestId, true);
        }

        private async void OnRejectClick(object sender, RoutedEventArgs eventArgs)
        {
            Button button = (Button)sender;
            PendingFriendRequest friendRequest = (PendingFriendRequest)button.DataContext;

            await ProcessFriendRequestAsync(friendRequest.FriendRequestId, false);
        }

        internal async Task ProcessFriendRequestAsync(int friendRequestId, bool accept)
        {
            listViewFriendRequests.IsEnabled = false;

            try
            {
                if (accept)
                {
                    await _acceptFriendRequest(friendRequestId);
                }
                else
                {
                    await _rejectFriendRequest(friendRequestId);
                }

                await LoadFriendRequestsAsync();
            }
            catch (FaultException<FriendFault>)
            {
                _showUpdateError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException, "A communication failure prevented the friend request update.");

                _showUpdateError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The friend request update exceeded the time limit.");

                _showUpdateError();
            }
            finally
            {
                listViewFriendRequests.IsEnabled = true;
            }
        }

        private void ShowFriendRequestUpdateError()
        {
            var alertDialog = new AlertDialog(
                Properties.Resources.TextBlock_FriendRequestUpdateErrorTitle,
                Properties.Resources.TextBlock_FriendRequestUpdateErrorMessage,
                AlertType.Error);

            alertDialog.Owner = Window.GetWindow(this);
            alertDialog.ShowDialog();
        }

        private void ShowFriendRequestsError()
        {
            var alertDialog = new AlertDialog(
                Properties.Resources.TextBlock_FriendRequestErrorTitle,
                Properties.Resources.TextBlock_FriendRequestErrorMessage,
                AlertType.Error);

            alertDialog.Owner = Window.GetWindow(this);
            alertDialog.ShowDialog();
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
