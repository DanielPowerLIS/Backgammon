using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Shapes;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Controllers;
using Backgammon.Client.Controllers.Session;
using Backgammon.Client.FriendReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class FriendsTests
    {
        private const string SessionId = "friends-session";
        private const int FirstId = 31;
        private const int SecondId = 32;
        private readonly Friend _first = new Friend { AccountId = FirstId, Username = "Rosa" };
        private readonly Friend _second = new Friend { AccountId = SecondId, Username = "Alex" };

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
        public void LoadFriendsAsync_ValidSession_DisplaysFriendsForItsSession()
        {
            string requestedSession = null;
            Task<Friend[]> Find(string session)
            {
                requestedSession = session;
                return Task.FromResult(new[] { _first, _second });
            }
            var page = new Friends(Find, IgnoreRemoval);

            Load(page);

            Friend[] items = page.listViewFriends.Items.Cast<Friend>().ToArray();
            Assert.AreEqual((SessionId, 2, FirstId, SecondId),
                (requestedSession, items.Length, items[0].AccountId, items[1].AccountId));
        }

        [TestMethod]
        public void LoadFriendsAsync_RefreshedListIsEmpty_ClearsExistingRows()
        {
            var replies = new Queue<Task<Friend[]>>();
            replies.Enqueue(Task.FromResult(new[] { _first }));
            replies.Enqueue(NoFriends(SessionId));
            var page = new Friends(session => replies.Dequeue(), IgnoreRemoval);
            Load(page);

            Load(page);

            Assert.AreEqual(0, page.listViewFriends.Items.Count);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void LoadFriendsAsync_MissingOrBlankSession_ShowsSessionNoticeWithoutQuery(bool blankSession)
        {
            if (blankSession)
            {
                PlayerSessionContext.SaveSession(new PlayerSession { SessionId = " " });
            }
            else
            {
                PlayerSessionContext.ClearSession();
            }

            int queries = 0;
            Task<Friend[]> Find(string session)
            {
                queries++;
                return NoFriends(session);
            }
            var errors = new List<string>();
            var page = new Friends(Find, IgnoreRemoval, errors.Add);

            Load(page);

            Assert.AreEqual((0, Resources.Message_FriendsLoadSessionUnavailable), (queries, errors.Single()));
        }

        [TestMethod]
        [DataRow(ErrorCodes.SessionExpired, nameof(Resources.Message_FriendsLoadSessionUnavailable))]
        [DataRow(ErrorCodes.ServiceUnavailable, nameof(Resources.Message_FriendRequestServiceUnavailable))]
        [DataRow("UnexpectedCode", nameof(Resources.TextBlock_FriendsRetrievalErrorMessage))]
        public void LoadFriendsAsync_ServiceRejectsRequest_ShowsMessageForFault(string code, string messageKey)
        {
            var fault = new FaultException<FriendFault>(new FriendFault { ErrorCode = code });
            Task<Friend[]> failure = Task.FromException<Friend[]>(fault);
            var errors = new List<string>();
            var page = new Friends(session => failure, IgnoreRemoval, errors.Add);
            string expected = Resources.ResourceManager.GetString(messageKey, Resources.Culture);

            Load(page);

            CollectionAssert.AreEqual(new[] { expected }, errors);
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void LoadFriendsAsync_TransportFails_ShowsFriendsRetrievalNotice(ViewServiceFailure kind)
        {
            Task<Friend[]> failure = Task.FromException<Friend[]>(kind.CreateException<FriendFault>());
            var errors = new List<string>();
            var page = new Friends(session => failure, IgnoreRemoval, errors.Add);

            Load(page);

            CollectionAssert.AreEqual(new[] { Resources.TextBlock_FriendsRetrievalErrorMessage }, errors);
        }

        [TestMethod]
        [DataRow(FriendStatus.Offline, "#FFFF4545")]
        [DataRow(FriendStatus.Available, "#FF37D764")]
        [DataRow(FriendStatus.Busy, "#FF00C9F2")]
        public void FriendRow_BindsUsernameAndStatusIndicator(FriendStatus status, string color)
        {
            _first.Status = status;
            var page = new Friends(session => Task.FromResult(new[] { _first }), IgnoreRemoval);
            Load(page);

            Grid row = WpfViewInput.RenderRow(page.listViewFriends, _first);

            StackPanel identity = row.Children.OfType<StackPanel>().Single();
            var indicator = identity.Children.OfType<Ellipse>().Single();
            var name = identity.Children.OfType<TextBlock>().Single();
            Assert.AreEqual((_first.Username, color), (name.Text, indicator.Fill.ToString()));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void RemoveButton_ConfirmationControlsRemovalAndRefresh(bool confirm)
        {
            int loads = 0;
            Task<Friend[]> Find(string session)
            {
                loads++;
                Friend[] snapshot = loads == 1 ? new[] { _first, _second } : new[] { _first };
                return Task.FromResult(snapshot);
            }
            var removed = new List<int>();
            Task Remove(int id)
            {
                removed.Add(id);
                return Task.CompletedTask;
            }
            var prompts = new List<(string Title, string Message)>();
            bool Confirm(string title, string message)
            {
                prompts.Add((title, message));
                return confirm;
            }
            var page = new Friends(Find, Remove, confirmFriendRemoval: Confirm);
            Load(page);
            Grid row = WpfViewInput.RenderRow(page.listViewFriends, _second);
            Button remove = row.Children.OfType<Button>().Single(button => Equals(button.Content, Resources.Button_Remove));

            WpfViewInput.Click(remove);

            string prompt = string.Format(Resources.TextBlock_RemoveFriendConfirmationMessage, _second.Username);
            Assert.AreEqual(((Resources.Title_FriendRemoval, prompt), confirm ? SecondId : 0, confirm ? 2 : 1,
                    confirm ? 1 : 2),
                (prompts.Single(), removed.SingleOrDefault(), loads, page.listViewFriends.Items.Count));
        }

        [TestMethod]
        public void RemoveFriendAsync_ServiceRequestPending_DisablesTheListUntilCompletion()
        {
            var response = new TaskCompletionSource<bool>();
            var page = new Friends(NoFriends, id => response.Task);

            Task removal = DispatcherWait.StartTask(() => page.RemoveFriendAsync(FirstId));
            bool enabledWhileWaiting = page.listViewFriends.IsEnabled;
            response.SetResult(true);
            DispatcherWait.Until(() => removal.IsCompleted);
            removal.GetAwaiter().GetResult();

            Assert.AreEqual((false, true), (enabledWhileWaiting, page.listViewFriends.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void RemoveFriendAsync_ServiceFails_RestoresListAndShowsRemovalNotice(ViewServiceFailure kind)
        {
            Task failure = Task.FromException(kind.CreateException<FriendFault>());
            int errors = 0;
            var page = new Friends(session => Task.FromResult(new[] { _first }), accountId => failure,
                showFriendRemovalError: () => errors++);
            Load(page);

            page.RemoveFriendAsync(FirstId).GetAwaiter().GetResult();

            Assert.AreEqual((1, true, 1), (errors, page.listViewFriends.IsEnabled, page.listViewFriends.Items.Count));
        }

        private static void Load(Friends page)
        {
            page.LoadFriendsAsync().GetAwaiter().GetResult();
        }

        private static Task<Friend[]> NoFriends(string session)
        {
            return Task.FromResult(System.Array.Empty<Friend>());
        }

        private static Task IgnoreRemoval(int accountId)
        {
            return Task.CompletedTask;
        }
    }
}
