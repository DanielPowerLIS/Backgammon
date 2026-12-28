using System;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Views.Dialog;
using Backgammon.Client.Views.Models;

namespace Backgammon.Client.Tests.Views.Dialog
{
    [STATestClass]
    public sealed class ChangeAvatarDialogTests
    {
        private ChangeAvatarDialog _dialog;

        [TestCleanup]
        public void CloseDialog()
        {
            _dialog?.Close();
        }

        [TestMethod]
        public void Constructor_MissingAvatar_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ChangeAvatarDialog(null));
        }

        [TestMethod]
        public void Constructor_SelectedAvatar_SetsPreviewDataContext()
        {
            var avatar = new AvatarOption(7, AvatarImageTestData.CreatePng());

            _dialog = new ChangeAvatarDialog(avatar);

            Assert.AreEqual((avatar, (object)avatar), (_dialog.SelectedAvatar, _dialog.DataContext));
        }

        [TestMethod]
        public void ShowFor_MissingOwner_ThrowsArgumentNullException()
        {
            var avatar = new AvatarOption(7, AvatarImageTestData.CreatePng());
            _dialog = new ChangeAvatarDialog(avatar);

            Assert.Throws<ArgumentNullException>(() => _dialog.ShowFor(null));
        }
    }
}
