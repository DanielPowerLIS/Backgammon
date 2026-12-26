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
        private readonly FriendController _friendController;
        private static readonly IApplicationLogger ApplicationLogger = 
            new Log4NetApplicationLogger(typeof(FriendRequests));
        public FriendRequests()
        {
            InitializeComponent();

            _friendController = new FriendController();
            Loaded += OnFriendRequestsLoaded;
        }

        private async void OnFriendRequestsLoaded(object sender, RoutedEventArgs eventArgs)
        {
            await LoadFriendRequestsAsync();
        }

        private async Task LoadFriendRequestsAsync()
        {
            try
            {
                PendingFriendRequest[] friendRequests = await _friendController.GetFriendRequestsAsync();
                listViewFriendRequests.ItemsSource = friendRequests;
            }
            catch (FaultException<FriendFault>)
            {
                ShowFriendRequestsError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException,
                    "A communication failure prevented the client from loading friend requests.");

                ShowFriendRequestsError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The client timed out while requesting the friend requests list.");

                ShowFriendRequestsError();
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

        private async Task ProcessFriendRequestAsync(int friendRequestId, bool accept)
        {
            listViewFriendRequests.IsEnabled = false;

            try
            {
                if (accept)
                {
                    await _friendController.AcceptFriendRequestAsync(friendRequestId);
                }
                else
                {
                    await _friendController.RejectFriendRequestAsync(friendRequestId);
                }

                await LoadFriendRequestsAsync();
            }
            catch (FaultException<FriendFault>)
            {
                ShowFriendRequestUpdateError();
            }
            catch (CommunicationException communicationException)
            {
                ApplicationLogger.LogError(
                    communicationException, "A communication failure prevented the friend request update.");

                ShowFriendRequestUpdateError();
            }
            catch (TimeoutException timeoutException)
            {
                ApplicationLogger.LogError(
                    timeoutException, "The friend request update exceeded the time limit.");

                ShowFriendRequestUpdateError();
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
