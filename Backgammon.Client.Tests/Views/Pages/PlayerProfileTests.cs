using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Controllers;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Properties;

using PlayerProfilePage = Backgammon.Client.Views.Pages.PlayerProfile;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class PlayerProfileTests
    {
        [TestInitialize]
        public void LoadThemeResources()
        {
            WpfTestApplication.LoadResources();
        }

        [TestMethod]
        [DataRow(ErrorCodes.SessionExpired, true, nameof(Resources.Message_ProfileLoadSessionExpired))]
        [DataRow(ErrorCodes.AccessDenied, false, nameof(Resources.Message_ProfileAccessDenied))]
        [DataRow(ErrorCodes.ProfileNotFound, true, nameof(Resources.Message_OwnProfileNotFound))]
        [DataRow(ErrorCodes.ProfileNotFound, false, nameof(Resources.Message_ProfileNotFound))]
        [DataRow(ErrorCodes.ServiceUnavailable, true, nameof(Resources.Message_ProfileServiceUnavailable))]
        public void GetProfileLoadErrorMessage_KnownError_UsesSpecificProfileMessage(
            string errorCode, bool ownProfile, string messageKey)
        {
            string expected = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            string message = PlayerProfilePage.GetProfileLoadErrorMessage(errorCode, ownProfile);

            Assert.AreEqual(expected, message);
        }

        [TestMethod]
        public void Constructor_FriendsProfile_DisablesAvatarAndHidesEditingActions()
        {
            var page = new PlayerProfilePage(17, "Friend");

            Assert.AreEqual((false, Visibility.Collapsed, Visibility.Collapsed, Visibility.Collapsed),
                (page.ellipseAvatar.IsHitTestVisible, page.buttonEditDescription.Visibility,
                    page.buttonSaveDescription.Visibility, page.buttonCancelDescription.Visibility));
        }

        [TestMethod]
        public void PopulateProfile_AccountDataPresent_DisplaysAccountStatsAndDate()
        {
            var page = new PlayerProfilePage();
            var data = new PlayerProfile
            {
                AccountCode = "AB123456",
                Points = 120,
                Wins = 4,
                RegistrationDate = new DateTime(2026, 10, 1)
            };

            page.PopulateProfile(data);

            Assert.AreEqual((data.AccountCode, "120", "4", data.RegistrationDate.ToShortDateString()),
                (page.textBlockId.Text, page.textBlockPoints.Text, page.textBlockWins.Text,
                    page.textBlockRegistrationDate.Text));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("   ")]
        public void PopulateProfile_MissingDescription_DisplaysLocalizedPlaceholder(string description)
        {
            var page = new PlayerProfilePage();
            var data = new PlayerProfile { Description = description };

            page.PopulateProfile(data);

            Assert.AreEqual(Resources.TextBlock_NoDescription, page.textBlockDescription.Text);
        }

        [TestMethod]
        public void EditDescription_Click_PrefillsEditorAndShowsEditingControls()
        {
            const string currentDescription = "Ready for a match.";
            var page = new PlayerProfilePage();
            page.PopulateProfile(new PlayerProfile { Description = currentDescription });

            WpfViewInput.Click(page.buttonEditDescription);

            Assert.AreEqual((currentDescription, Visibility.Visible, Visibility.Visible, Visibility.Collapsed),
                (page.textBoxDescription.Text, page.textBoxDescription.Visibility,
                    page.buttonSaveDescription.Visibility, page.textBlockDescription.Visibility));
        }

        [TestMethod]
        public void CancelDescription_DraftWasEdited_RestoresSavedDescription()
        {
            const string savedDescription = "Ready for a match.";
            var page = new PlayerProfilePage();
            page.PopulateProfile(new PlayerProfile { Description = savedDescription });
            WpfViewInput.Click(page.buttonEditDescription);
            page.textBoxDescription.Text = "A draft edit.";

            WpfViewInput.Click(page.buttonCancelDescription);

            Assert.AreEqual((savedDescription, savedDescription, Visibility.Collapsed, Visibility.Visible),
                (page.textBoxDescription.Text, page.textBlockDescription.Text,
                    page.textBoxDescription.Visibility, page.buttonEditDescription.Visibility));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void PopulateProfile_AvatarImageMissing_UsesDefaultBrush(bool missingAvatar)
        {
            var page = new PlayerProfilePage();
            var data = new PlayerProfile
            {
                Avatar = missingAvatar ? null : new Avatar { ImageBytes = Array.Empty<byte>() }
            };
            object defaultBrush = page.FindResource("CyanAccentBrush");

            page.PopulateProfile(data);

            Assert.AreSame(defaultBrush, page.ellipseAvatar.Fill);
        }

        [TestMethod]
        public void PopulateProfile_ValidAvatar_DecodesImageForDisplay()
        {
            var page = new PlayerProfilePage();
            var data = new PlayerProfile
            {
                Avatar = new Avatar { ImageBytes = AvatarImageTestData.CreatePng() }
            };

            page.PopulateProfile(data);

            var image = (BitmapSource)((ImageBrush)page.ellipseAvatar.Fill).ImageSource;
            Assert.AreEqual((AvatarImageTestData.Width, AvatarImageTestData.Height), (image.PixelWidth, image.PixelHeight));
        }
    }
}
