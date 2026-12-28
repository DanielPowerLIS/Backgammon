using System;
using System.Windows;
using System.Windows.Media.Imaging;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.PreinitiationReference;
using Backgammon.Client.Properties;

using LobbyData = Backgammon.Client.PreinitiationReference.Lobby;
using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class LobbyTests
    {
        private const string RoomId = "ABC123";
        private const string HostUsername = "Rosa";
        private const string GuestUsername = "Alex";
        private const int HostId = 11;
        private const int GuestId = 12;

        [TestCleanup]
        public void ClearContexts()
        {
            LobbyContext.ClearLobby();
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        [DataRow(true, false, false, true, false)]
        [DataRow(true, true, false, false, false)]
        [DataRow(true, false, true, false, true)]
        [DataRow(false, false, true, false, false)]
        public void RenderPlayers_PlayerRoleAndGuestSlot_ControlInviteAndMatchActions(
            bool isHost, bool isGuestAccount, bool hasGuest, bool canInvite, bool canStart)
        {
            LobbyPage page = CreatePage(isHost, isGuestAccount, hasGuest);

            page.RenderPlayers();

            Visibility expectedInvite = canInvite ? Visibility.Visible : Visibility.Collapsed;
            Visibility expectedHostActions = canStart ? Visibility.Visible : Visibility.Collapsed;
            Assert.AreEqual((expectedInvite, expectedHostActions, expectedHostActions, canStart),
                (page.buttonInviteFriend.Visibility, page.buttonKick.Visibility, page.buttonPlay.Visibility,
                    page.buttonPlay.IsEnabled));
        }

        [TestMethod]
        public void RenderPlayers_OccupiedLobby_DisplaysRoomCodeAndBothNames()
        {
            LobbyPage page = CreatePage(isHost: true, isGuestAccount: false, hasGuest: true);

            page.RenderPlayers();

            Assert.AreEqual((RoomId, HostUsername, GuestUsername),
                (page.textBlockRoomCode.Text, page.textBlockHostUsername.Text, page.textBlockGuestUsername.Text));
        }

        [TestMethod]
        public void RenderPlayers_HostAvatarProvided_DecodesImage()
        {
            LobbyPage page = CreatePage(isHost: true, isGuestAccount: false, hasGuest: false);
            LobbyContext.GetLobby().HostAvatarBytes = AvatarImageTestData.CreatePng();

            page.RenderPlayers();

            var avatar = (BitmapSource)page.imageHost.Source;
            Assert.AreEqual((AvatarImageTestData.Width, AvatarImageTestData.Height),
                (avatar.PixelWidth, avatar.PixelHeight));
        }

        [TestMethod]
        public void RenderPlayers_GuestLeaves_ClearsPreviousAvatarAndGuestName()
        {
            LobbyPage page = CreatePage(isHost: true, isGuestAccount: false, hasGuest: true);
            LobbyData lobby = LobbyContext.GetLobby();
            lobby.GuestAvatarBytes = AvatarImageTestData.CreatePng();
            page.RenderPlayers();
            lobby.GuestAvatarBytes = Array.Empty<byte>();
            lobby.GuestUsername = string.Empty;
            lobby.GuestPlayerId = 0;

            page.RenderPlayers();

            Assert.AreEqual((null, string.Empty), (page.imageGuest.Source, page.textBlockGuestUsername.Text));
        }

        [TestMethod]
        [DataRow(LobbyCloseReason.HostLeft, nameof(Resources.TextBlock_LobbyClosedTitle),
            nameof(Resources.TextBlock_LobbyClosedMessage))]
        [DataRow(LobbyCloseReason.PlayerKicked, nameof(Resources.TextBlock_LobbyKickedTitle),
            nameof(Resources.TextBlock_LobbyKickedMessage))]
        [DataRow(LobbyCloseReason.PreparationTimedOut, nameof(Resources.Title_PreparationTimedOut),
            nameof(Resources.Message_PreparationTimedOut))]
        public void GetLobbyClosedMessage_KnownReason_SelectsMatchingTitleAndBody(
            LobbyCloseReason reason, string titleKey, string messageKey)
        {
            string title = Resources.ResourceManager.GetString(titleKey, Resources.Culture);
            string body = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            var notice = LobbyPage.GetLobbyClosedMessage(reason);

            Assert.AreEqual((title, body), notice);
        }

        private static LobbyPage CreatePage(bool isHost, bool isGuestAccount, bool hasGuest)
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession
            {
                PlayerId = isHost ? HostId : GuestId,
                IsGuest = isGuestAccount
            });
            LobbyContext.SaveLobby(new LobbyData
            {
                RoomId = RoomId,
                HostPlayerId = HostId,
                HostUsername = HostUsername,
                GuestPlayerId = hasGuest ? GuestId : 0,
                GuestUsername = hasGuest ? GuestUsername : string.Empty
            });

            return new LobbyPage(CloseTestConnection);
        }

        private static void CloseTestConnection()
        {
        }
    }
}
