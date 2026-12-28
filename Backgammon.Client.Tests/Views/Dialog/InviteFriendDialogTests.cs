using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.FriendReference;
using Backgammon.Client.Views.Dialog;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    public sealed class InviteFriendDialogTests
    {
        private InviteFriendDialog _dialog;

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        public void Constructor_MissingFriendList_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new InviteFriendDialog(null));
        }

        [TestMethod]
        public void Constructor_EmptyFriendList_ShowsPlaceholder()
        {
            _dialog = new InviteFriendDialog(Array.Empty<Friend>());

            Assert.AreEqual((0, Visibility.Visible),
                (_dialog.listViewFriends.Items.Count, _dialog.textBlockNoFriends.Visibility));
        }

        [TestMethod]
        [DataRow(FriendStatus.Available, true, "#FF37D764")]
        [DataRow(FriendStatus.Busy, false, "#FF00C9F2")]
        public void FriendRow_PlayerStatusControlsInviteButtonAndIndicator(
            FriendStatus status, bool canInvite, string expectedColor)
        {
            var friend = new Friend { AccountId = 17, Username = "Rosa", Status = status };
            _dialog = new InviteFriendDialog(new[] { friend });

            var presenter = new ContentPresenter
            {
                Content = friend,
                ContentTemplate = _dialog.listViewFriends.ItemTemplate
            };
            presenter.Measure(new Size(400, 45));

            var row = (Grid)VisualTreeHelper.GetChild(presenter, 0);
            Button invite = row.Children.OfType<Button>().Single();
            Ellipse indicator = row.Children.OfType<Ellipse>().Single();
            Assert.AreEqual((canInvite, expectedColor), (invite.IsEnabled, indicator.Fill.ToString()));
        }
    }
}
