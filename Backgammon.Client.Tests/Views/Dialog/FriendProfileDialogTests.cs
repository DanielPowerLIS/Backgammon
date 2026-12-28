using System;
using System.Windows.Media;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    public sealed class FriendProfileDialogTests
    {
        private const int AccountId = 13;
        private const string Username = "Rosa";
        private FriendProfileDialog _dialog;

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(-1)]
        public void Constructor_InvalidAccountId_ThrowsArgumentOutOfRangeException(int accountId)
        {
            ImageSource avatar = CreateAvatar();

            Assert.Throws<ArgumentOutOfRangeException>(() => new FriendProfileDialog(accountId, Username, avatar));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("   ")]
        public void Constructor_MissingUsername_ThrowsArgumentException(string username)
        {
            ImageSource avatar = CreateAvatar();

            Assert.Throws<ArgumentException>(() => new FriendProfileDialog(AccountId, username, avatar));
        }

        [TestMethod]
        public void Constructor_MissingAvatar_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new FriendProfileDialog(AccountId, Username, null));
        }

        [TestMethod]
        public void Constructor_ValidPlayer_BindsUsernameAndAvatar()
        {
            ImageSource avatar = CreateAvatar();

            _dialog = new FriendProfileDialog(AccountId, Username, avatar);

            Assert.AreEqual((AccountId, Username, avatar),
                (_dialog.AccountId, _dialog.textBlockUsername.Text, _dialog.imageBrushAvatar.ImageSource));
        }

        [TestMethod]
        public void ShowFor_MissingOwner_ThrowsArgumentNullException()
        {
            ImageSource avatar = CreateAvatar();
            _dialog = new FriendProfileDialog(AccountId, Username, avatar);

            Assert.Throws<ArgumentNullException>(() => _dialog.ShowFor(null));
        }

        private static ImageSource CreateAvatar()
        {
            return new AvatarOption(7, AvatarImageTestData.CreatePng()).Image;
        }
    }
}
