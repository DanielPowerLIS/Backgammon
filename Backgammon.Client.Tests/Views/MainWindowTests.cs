using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.InvitationReference;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Pages;

using LobbyPage = Backgammon.Client.Views.Pages.Lobby;

namespace Backgammon.Client.Tests.Views
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class MainWindowTests
    {
        private const double MenuMinWidth = 975;
        private const double MenuMinHeight = 575;
        private static readonly DateTime Arrival = new DateTime(2026, 1, 10, 10, 0, 0, DateTimeKind.Utc);

        private MainWindow _window;
        private Home _home;
        private Frame NavigationFrame => _window.MainFrame;

        [TestInitialize]
        public void OpenWindow()
        {
            WpfTestApplication.LoadResources();
            _home = new Home(() => Task.CompletedTask);
            _window = new MainWindow(_home) { MinWidth = MenuMinWidth, MinHeight = MenuMinHeight };
            DispatcherWait.Until(() => ReferenceEquals(NavigationFrame.Content, _home));
        }

        [TestCleanup]
        public void CloseWindow()
        {
            _window?.Close();
        }

        [TestMethod]
        public void OpenWindow_StartsAtHome()
        {
            Assert.AreSame(_home, NavigationFrame.Content);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void Navigate_UsesEnabledStateOfCurrentPage(bool enabled)
        {
            _home.IsEnabled = enabled;
            var destination = new Page();
            Page expectedPage = enabled ? destination : _home;

            bool accepted = NavigationFrame.Navigate(destination);
            if (accepted)
            {
                DispatcherWait.Until(() => ReferenceEquals(NavigationFrame.Content, destination));
            }

            Assert.AreSame(expectedPage, NavigationFrame.Content);
        }

        [TestMethod]
        public void Navigate_ToGame_MaximizesWindowAndSetsBoardMinimumSize()
        {
            GamePage game = CreateGame("match-first");

            WpfViewInput.Navigate(NavigationFrame, game);

            Assert.AreEqual((1100d, 650d, WindowState.Maximized), GetWindowLayout());
        }

        [TestMethod]
        [DataRow(WindowState.Normal)]
        [DataRow(WindowState.Minimized)]
        public void Navigate_FromGameToMenu_RestoresWindowLayout(WindowState previousState)
        {
            _window.WindowState = previousState;
            WpfViewInput.Navigate(NavigationFrame, CreateGame("match-first"));

            WpfViewInput.Navigate(NavigationFrame, new Page());

            Assert.AreEqual((MenuMinWidth, MenuMinHeight, previousState), GetWindowLayout());
        }

        [TestMethod]
        public void Navigate_BetweenGames_KeepsOriginalMenuLayoutForReturn()
        {
            WpfViewInput.Navigate(NavigationFrame, CreateGame("match-first"));
            WpfViewInput.Navigate(NavigationFrame, CreateGame("match-second"));

            WpfViewInput.Navigate(NavigationFrame, new Page());

            Assert.AreEqual((MenuMinWidth, MenuMinHeight, WindowState.Normal), GetWindowLayout());
        }

        [TestMethod]
        public void Navigate_FromGameBackToLobby_RestoresWindowLayout()
        {
            WpfViewInput.Navigate(NavigationFrame, CreateGame("match-first"));

            WpfViewInput.Navigate(NavigationFrame, CreateLobby());

            Assert.AreEqual((MenuMinWidth, MenuMinHeight, WindowState.Normal), GetWindowLayout());
        }

        [TestMethod]
        public void CanShowInvitation_WhenCallbackHasNoInvitation_ReturnsFalse()
        {
            bool canDisplay = MainWindow.CanShowInvitation(null, _home, Arrival);

            Assert.IsFalse(canDisplay);
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(0)]
        public void CanShowInvitation_AtOrAfterDeadline_ReturnsFalse(int expirationOffset)
        {
            var invitation = new Invitation { ExpiresAtUtc = Arrival.AddSeconds(expirationOffset) };

            bool canDisplay = MainWindow.CanShowInvitation(invitation, _home, Arrival);

            Assert.IsFalse(canDisplay);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void CanShowInvitation_AlreadyInLobbyOrGame_ReturnsFalse(bool inGame)
        {
            Page activePage = inGame ? (Page)CreateGame("match-first") : CreateLobby();
            var invitation = new Invitation { ExpiresAtUtc = Arrival.AddSeconds(30) };

            bool canDisplay = MainWindow.CanShowInvitation(invitation, activePage, Arrival);

            Assert.IsFalse(canDisplay);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void CanShowInvitation_ValidInvitationOnMenuOrSettings_ReturnsTrue(bool inSettings)
        {
            Page activePage = inSettings ? (Page)new Backgammon.Client.Views.Pages.Settings() : new MainMenu();
            var invitation = new Invitation { ExpiresAtUtc = Arrival.AddSeconds(30) };

            bool canDisplay = MainWindow.CanShowInvitation(invitation, activePage, Arrival);

            Assert.IsTrue(canDisplay);
        }

        private (double Width, double Height, WindowState State) GetWindowLayout()
        {
            return (_window.MinWidth, _window.MinHeight, _window.WindowState);
        }

        private static GamePage CreateGame(string matchId)
        {
            var session = new MatchSession { MatchId = matchId, RoomId = "ABC123" };
            return new GamePage(session);
        }

        private static LobbyPage CreateLobby()
        {
            return new LobbyPage(CloseLobby);
        }

        private static void CloseLobby()
        {
        }
    }
}
