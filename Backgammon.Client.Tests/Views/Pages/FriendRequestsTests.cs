using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.FriendReference;
using Backgammon.Client.Properties;
using Backgammon.Client.Views.Pages;

namespace Backgammon.Client.Tests.Views.Pages
{
    [STATestClass]
    [DoNotParallelize]
    public sealed class FriendRequestsTests
    {
        private const int FirstRequestId = 31;
        private const int SecondRequestId = 32;
        private readonly PendingFriendRequest _first = CreateRequest(FirstRequestId, "Rosa");
        private readonly PendingFriendRequest _second = CreateRequest(SecondRequestId, "Alex");

        [TestInitialize]
        public void LoadThemeResources()
        {
            WpfTestApplication.LoadResources();
        }

        [TestMethod]
        public void LoadFriendRequestsAsync_ServiceReturnsPendingRequests_DisplaysBothRequests()
        {
            var expected = new[] { _first, _second };
            var page = new FriendRequests(() => Task.FromResult(expected), IgnoreRequest, IgnoreRequest);

            Load(page);

            CollectionAssert.AreEqual(expected, page.listViewFriendRequests.Items.Cast<PendingFriendRequest>().ToArray());
        }

        [TestMethod]
        public void LoadFriendRequestsAsync_RefreshedListIsEmpty_ClearsPreviousRequests()
        {
            var snapshots = new Queue<Task<PendingFriendRequest[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { _first }));
            snapshots.Enqueue(EmptyRequests());
            var page = new FriendRequests(snapshots.Dequeue, IgnoreRequest, IgnoreRequest);
            Load(page);

            Load(page);

            Assert.AreEqual(0, page.listViewFriendRequests.Items.Count);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void RequestButton_Click_ProcessesSelectedRequestAndRefreshesList(bool accept)
        {
            var snapshots = new Queue<Task<PendingFriendRequest[]>>();
            snapshots.Enqueue(Task.FromResult(new[] { _first, _second }));
            snapshots.Enqueue(Task.FromResult(new[] { _first }));
            var decisions = new List<(int RequestId, bool Accepted)>();
            Task Accept(int requestId)
            {
                decisions.Add((requestId, true));
                return Task.CompletedTask;
            }
            Task Reject(int requestId)
            {
                decisions.Add((requestId, false));
                return Task.CompletedTask;
            }
            var page = new FriendRequests(snapshots.Dequeue, Accept, Reject);
            Load(page);
            Grid row = WpfViewInput.RenderRow(page.listViewFriendRequests, _second);
            string label = accept ? Resources.Button_Accept : Resources.Button_Reject;
            Button action = row.Children.OfType<Button>().Single(button => Equals(button.Content, label));

            WpfViewInput.Click(action);

            Assert.AreEqual(((SecondRequestId, accept), FirstRequestId, true),
                (decisions.Single(), VisibleRequests(page).Single().FriendRequestId, page.listViewFriendRequests.IsEnabled));
        }

        [TestMethod]
        public void ProcessFriendRequestAsync_WaitingForServiceResponse_DisablesListUntilUpdated()
        {
            var completion = new TaskCompletionSource<bool>();
            var page = new FriendRequests(EmptyRequests, id => completion.Task, IgnoreRequest);

            Task processing = DispatcherWait.StartTask(() => page.ProcessFriendRequestAsync(FirstRequestId, accept: true));
            bool enabledWhileWaiting = page.listViewFriendRequests.IsEnabled;
            completion.SetResult(true);
            DispatcherWait.Until(() => processing.IsCompleted);
            processing.GetAwaiter().GetResult();

            Assert.AreEqual((false, true), (enabledWhileWaiting, page.listViewFriendRequests.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void ProcessFriendRequestAsync_ServiceFails_ShowsUpdateErrorAndRestoresList(ViewServiceFailure kind)
        {
            int loadCount = 0;
            int errors = 0;
            Task<PendingFriendRequest[]> GetRequests()
            {
                loadCount++;
                return Task.FromResult(new[] { _first });
            }
            Task failure = Task.FromException(kind.CreateException<FriendFault>());
            var page = new FriendRequests(GetRequests, IgnoreRequest, requestId => failure,
                showUpdateError: () => errors++);
            Load(page);

            page.ProcessFriendRequestAsync(FirstRequestId, accept: false).GetAwaiter().GetResult();

            Assert.AreEqual((1, 1, FirstRequestId, true),
                (errors, loadCount, VisibleRequests(page).Single().FriendRequestId, page.listViewFriendRequests.IsEnabled));
        }

        [TestMethod]
        [DataRow(ViewServiceFailure.ServiceFault)]
        [DataRow(ViewServiceFailure.ConnectionLost)]
        [DataRow(ViewServiceFailure.Timeout)]
        public void LoadFriendRequestsAsync_ServiceFails_ShowsLoadError(ViewServiceFailure kind)
        {
            int errors = 0;
            Task<PendingFriendRequest[]> failure =
                Task.FromException<PendingFriendRequest[]>(kind.CreateException<FriendFault>());
            var page = new FriendRequests(() => failure, IgnoreRequest, IgnoreRequest,
                showLoadError: () => errors++);

            Load(page);

            Assert.AreEqual((1, 0), (errors, page.listViewFriendRequests.Items.Count));
        }

        [TestMethod]
        public void RenderRow_PendingRequest_ShowsSenderUsername()
        {
            var page = new FriendRequests(() => Task.FromResult(new[] { _first }), IgnoreRequest, IgnoreRequest);
            Load(page);

            Grid row = WpfViewInput.RenderRow(page.listViewFriendRequests, _first);

            Assert.AreEqual(_first.SenderUsername, row.Children.OfType<TextBlock>().Single().Text);
        }

        private static PendingFriendRequest[] VisibleRequests(FriendRequests page)
        {
            return page.listViewFriendRequests.Items.Cast<PendingFriendRequest>().ToArray();
        }

        private static void Load(FriendRequests page)
        {
            page.LoadFriendRequestsAsync().GetAwaiter().GetResult();
        }

        private static Task<PendingFriendRequest[]> EmptyRequests()
        {
            return Task.FromResult(Array.Empty<PendingFriendRequest>());
        }

        private static Task IgnoreRequest(int requestId)
        {
            return Task.CompletedTask;
        }

        private static PendingFriendRequest CreateRequest(int requestId, string username)
        {
            return new PendingFriendRequest { FriendRequestId = requestId, SenderUsername = username };
        }
    }
}
