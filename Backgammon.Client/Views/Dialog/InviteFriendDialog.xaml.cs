using System;
using System.Windows;
using System.Windows.Controls;

using Backgammon.Client.FriendReference;

namespace Backgammon.Client.Views.Dialog
{
    public partial class InviteFriendDialog : Window
    {
        public int SelectedAccountId { get; private set; }

        public InviteFriendDialog(Friend[] friends)
        {
            if (friends == null)
            {
                throw new ArgumentNullException(nameof(friends));
            }

            InitializeComponent();

            listViewFriends.ItemsSource = friends;

            if (friends.Length == 0)
            {
                textBlockNoFriends.Visibility = Visibility.Visible;
            }
        }

        private void OnInviteClick(object sender, RoutedEventArgs eventArgs)
        {
            Button button = (Button)sender;
            Friend friend = (Friend)button.DataContext;

            if (friend.Status != FriendStatus.Available)
            {
                return;
            }

            SelectedAccountId = friend.AccountId;
            DialogResult = true;
        }
    }
}
