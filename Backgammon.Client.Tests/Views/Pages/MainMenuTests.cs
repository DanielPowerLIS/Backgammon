using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.MatchReference;
using Backgammon.Client.Views.Game;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class MainMenuTests
    {
        [TestInitialize]
        public void PrepareView()
        {
            WpfTestApplication.LoadResources();
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = 1 });
        }

        [TestCleanup]
        public void ClearSession()
        {
            PlayerSessionContext.ClearSession();
        }

        [TestMethod]
        public void RefreshMenuAsync_Guest_DisablesAccountActionsAndSkipsLookup()
        {
            PlayerSessionContext.SaveSession(new PlayerSession { PlayerId = 1, IsGuest = true });
            int queries = 0;
            Task<MatchSession> Find()
            {
                queries++;
                return NoActiveMatch();
            }
            var page = new MainMenu(Find, () => true);

            Refresh(page);

            Assert.AreEqual((false, false, false, Visibility.Collapsed, 0),
                (page.buttonProfile.IsEnabled, page.buttonFriends.IsEnabled, page.buttonLeaderboard.IsEnabled,
                    page.buttonContinueMatch.Visibility, queries));
        }

        [TestMethod]
        public void RefreshMenuAsync_NoActiveMatch_EnablesOnlyAccountActions()
        {
            var page = new MainMenu(NoActiveMatch, () => true);

            Refresh(page);

            Assert.AreEqual((true, true, true, Visibility.Collapsed, false),
                (page.buttonProfile.IsEnabled, page.buttonFriends.IsEnabled, page.buttonLeaderboard.IsEnabled,
                    page.buttonContinueMatch.Visibility, page.buttonContinueMatch.IsEnabled));
        }

        [TestMethod]
        public void RefreshMenuAsync_ActiveMatchFound_EnablesContinueAction()
        {
            MatchSession match = CreateMatch("active");
            var page = new MainMenu(() => Task.FromResult(match), () => true);

            Refresh(page);

            Assert.AreEqual((Visibility.Visible, true),
                (page.buttonContinueMatch.Visibility, page.buttonContinueMatch.IsEnabled));
        }

        [TestMethod]
        public void RefreshMenuAsync_PreviousMatchIsNoLongerActive_HidesContinueAction()
        {
            var replies = new Queue<Task<MatchSession>>();
            replies.Enqueue(Task.FromResult(CreateMatch("old")));
            replies.Enqueue(NoActiveMatch());
            var page = new MainMenu(replies.Dequeue, () => true);
            Refresh(page);

            Refresh(page);

            Assert.AreEqual((Visibility.Collapsed, false),
                (page.buttonContinueMatch.Visibility, page.buttonContinueMatch.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void RefreshMenuAsync_LookupFails_ShowsNoticeAndKeepsContinueHidden(ViewServiceFailure failure)
        {
            int notices = 0;
            Task<MatchSession> reply = Task.FromException<MatchSession>(failure.CreateException<MatchFault>());
            var page = new MainMenu(() => reply, () => true, () => notices++);

            Refresh(page);

            Assert.AreEqual((1, Visibility.Collapsed, false),
                (notices, page.buttonContinueMatch.Visibility, page.buttonContinueMatch.IsEnabled));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void RefreshMenuAsync_ViewClosedDuringLookup_DiscardsLateResponse(bool fails)
        {
            bool isLoaded = true;
            int notices = 0;
            var completion = new TaskCompletionSource<MatchSession>();
            var page = new MainMenu(() => completion.Task, () => isLoaded, () => notices++);
            Task refresh = DispatcherWait.StartTask(page.RefreshMenuAsync);
            isLoaded = false;

            CompleteLookup(completion, fails, "late");
            WaitForRefresh(refresh);

            Assert.AreEqual((0, Visibility.Collapsed, false),
                (notices, page.buttonContinueMatch.Visibility, page.buttonContinueMatch.IsEnabled));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void RefreshMenuAsync_OlderLookupCompletesLast_PreservesNewerResult(bool oldLookupFails)
        {
            int notices = 0;
            var navigated = new List<Page>();
            var old = new TaskCompletionSource<MatchSession>();
            MatchSession latest = CreateMatch("new");
            var replies = new Queue<Task<MatchSession>>();
            replies.Enqueue(old.Task);
            replies.Enqueue(Task.FromResult(latest));
            var page = new MainMenu(replies.Dequeue, () => true, () => notices++, navigated.Add);
            Task oldRefresh = DispatcherWait.StartTask(page.RefreshMenuAsync);
            Refresh(page);

            CompleteLookup(old, oldLookupFails, "old");
            WaitForRefresh(oldRefresh);
            WpfViewInput.Click(page.buttonContinueMatch);

            var game = (GamePage)navigated.Single();
            Assert.AreEqual((0, latest), (notices, game.CurrentMatch));
        }

        [TestMethod]
        [DataRow("buttonLeaderboard", typeof(Leaderboard))]
        [DataRow("buttonProfile", typeof(PlayerProfile))]
        [DataRow("buttonFriends", typeof(Friends))]
        [DataRow("buttonRules", typeof(Rules))]
        public void MenuButton_Click_NavigatesToSelectedPage(string buttonName, Type expectedType)
        {
            var navigated = new List<Page>();
            var page = new MainMenu(NoActiveMatch, () => true, navigate: navigated.Add);
            var button = (Button)page.FindName(buttonName);

            WpfViewInput.Click(button);

            Assert.AreEqual(expectedType, navigated.Single().GetType());
        }

        [TestMethod]
        public void ContinueButton_ActiveMatch_NavigatesWithExactSession()
        {
            var navigated = new List<Page>();
            MatchSession match = CreateMatch("resume");
            var page = new MainMenu(() => Task.FromResult(match), () => true, navigate: navigated.Add);
            Refresh(page);

            WpfViewInput.Click(page.buttonContinueMatch);

            Assert.AreSame(match, ((GamePage)navigated.Single()).CurrentMatch);
        }

        private static MatchSession CreateMatch(string id)
        {
            return new MatchSession { RoomId = "ABC123", MatchId = id, HostPlayerId = 1, GuestPlayerId = 2 };
        }

        private static Task<MatchSession> NoActiveMatch()
        {
            return Task.FromResult<MatchSession>(null);
        }

        private static void Refresh(MainMenu page)
        {
            page.RefreshMenuAsync().GetAwaiter().GetResult();
        }

        private static void CompleteLookup(TaskCompletionSource<MatchSession> completion, bool fails, string matchId)
        {
            if (fails)
            {
                completion.SetException(new TimeoutException("Simulated match lookup timeout."));
            }
            else
            {
                completion.SetResult(CreateMatch(matchId));
            }
        }

        private static void WaitForRefresh(Task refresh)
        {
            DispatcherWait.Until(() => refresh.IsCompleted);
            refresh.GetAwaiter().GetResult();
        }
    }
}
