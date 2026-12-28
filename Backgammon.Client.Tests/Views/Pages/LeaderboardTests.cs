using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.LeaderboardReference;
using Backgammon.Client.ProfileReference;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class LeaderboardTests
    {
        private const string SessionId = "test-leaderboard-session";
        private const int AvatarId = 7;
        private readonly PlayerStanding _first = new PlayerStanding { Username = "Rosa", Wins = 8, Points = 100 };
        private readonly PlayerStanding _second = new PlayerStanding { Username = "Alex", Wins = 4, Points = 400 };

        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession { SessionId = SessionId });
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void LoadLeaderboardAsync_StandingsReturned_DisplaysRowsInServerOrder()
        {
            var expected = new[] { _first, _second };
            Leaderboard page = CreatePage(expected, Array.Empty<Avatar>());

            Load(page);

            CollectionAssert.AreEqual(expected, page.listBoxLeaderboard.Items.Cast<PlayerStanding>().ToArray());
        }

        [TestMethod]
        public void LoadLeaderboardAsync_RefreshedRankingIsEmpty_ClearsPreviousRows()
        {
            var snapshots = new Queue<Task<PlayerStanding[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { _first }));
            snapshots.Enqueue(Task.FromResult(Array.Empty<PlayerStanding>()));
            var page = new Leaderboard(snapshots.Dequeue, EmptyAvatars);
            Load(page);

            Load(page);

            Assert.AreEqual(0, page.listBoxLeaderboard.Items.Count);
        }

        [TestMethod]
        [DataRow(0, "1")]
        [DataRow(1, "2")]
        public void PositionLoaded_RankingRow_ShowsOneBasedPosition(int index, string expectedPosition)
        {
            var standings = new[] { _first, _second };
            Leaderboard page = CreatePage(standings, Array.Empty<Avatar>());
            Load(page);
            Grid row = WpfViewInput.RenderRow(page.listBoxLeaderboard, standings[index]);
            TextBlock position = row.Children.OfType<TextBlock>().First();

            position.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            Assert.AreEqual(expectedPosition, position.Text);
        }

        [TestMethod]
        public void AvatarLoaded_MatchingImage_RendersImageForStanding()
        {
            _first.AvatarId = AvatarId;
            Leaderboard page = CreatePage(new[] { _first }, new[] { CreateAvatar(AvatarId) });
            Load(page);

            Ellipse ellipse = RenderAvatar(page, _first);

            var image = (BitmapSource)((ImageBrush)ellipse.Fill).ImageSource;
            Assert.AreEqual((AvatarImageTestData.Width, AvatarImageTestData.Height),
                (image.PixelWidth, image.PixelHeight));
        }

        [TestMethod]
        public void AvatarLoaded_ImageForAnotherAvatar_KeepsDefaultFill()
        {
            _first.AvatarId = AvatarId;
            Leaderboard page = CreatePage(new[] { _first }, new[] { CreateAvatar(AvatarId + 1) });
            Load(page);

            Ellipse ellipse = RenderAvatar(page, _first);

            Assert.IsInstanceOfType<SolidColorBrush>(ellipse.Fill);
        }

        [TestMethod]
        public void AvatarLoaded_ImageHasInvalidId_KeepsDefaultFill()
        {
            const int invalidAvatarId = 0;
            _first.AvatarId = invalidAvatarId;
            Leaderboard page = CreatePage(new[] { _first }, new[] { CreateAvatar(invalidAvatarId) });
            Load(page);

            Ellipse ellipse = RenderAvatar(page, _first);

            Assert.IsInstanceOfType<SolidColorBrush>(ellipse.Fill);
        }

        [TestMethod]
        public void LoadLeaderboardAsync_RefreshedAvatarListOmitsImage_RemovesImageFromCache()
        {
            _first.AvatarId = AvatarId;
            var snapshots = new Queue<Task<Avatar[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { CreateAvatar(AvatarId) }));
            snapshots.Enqueue(Task.FromResult(Array.Empty<Avatar>()));
            var page = new Leaderboard(() => Task.FromResult(new[] { _first }),
                session => snapshots.Dequeue());
            Load(page);

            Load(page);

            Assert.IsInstanceOfType<SolidColorBrush>(RenderAvatar(page, _first).Fill);
        }

        [TestMethod]
        public void LoadLeaderboardAsync_AvatarLookupTimesOut_StillDisplaysStandings()
        {
            var expected = new[] { _first };
            Task<Avatar[]> timeout = Task.FromException<Avatar[]>(new TimeoutException("Simulated avatar timeout."));
            var page = new Leaderboard(() => Task.FromResult(expected), session => timeout);

            Load(page);

            CollectionAssert.AreEqual(expected, page.listBoxLeaderboard.Items.Cast<PlayerStanding>().ToArray());
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void LoadLeaderboardAsync_StandingsUnavailable_ShowsErrorOnce(ViewServiceFailure kind)
        {
            int errors = 0;
            Task<PlayerStanding[]> failure = Task.FromException<PlayerStanding[]>(kind.CreateException<LeaderboardFault>());
            var page = new Leaderboard(() => failure, EmptyAvatars, () => errors++);

            Load(page);

            Assert.AreEqual((1, 0), (errors, page.listBoxLeaderboard.Items.Count));
        }

        private static void Load(Leaderboard page)
        {
            page.LoadLeaderboardAsync().GetAwaiter().GetResult();
        }

        private static Leaderboard CreatePage(PlayerStanding[] standings, Avatar[] avatars)
        {
            return new Leaderboard(() => Task.FromResult(standings), session => Task.FromResult(avatars));
        }

        private static Task<Avatar[]> EmptyAvatars(string session)
        {
            return Task.FromResult(Array.Empty<Avatar>());
        }

        private static Avatar CreateAvatar(int avatarId)
        {
            return new Avatar { AvatarId = avatarId, ImageBytes = AvatarImageTestData.CreatePng() };
        }

        private static Ellipse RenderAvatar(Leaderboard page, PlayerStanding standing)
        {
            Grid row = WpfViewInput.RenderRow(page.listBoxLeaderboard, standing);
            Ellipse ellipse = row.Children.OfType<Ellipse>().Single();
            ellipse.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            return ellipse;
        }
    }
}
