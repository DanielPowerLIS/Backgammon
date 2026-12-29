using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.FriendReference;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class FriendClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetFriendsAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new[] { new Friend() };
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            var result = await client.GetFriendsAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(FriendClient.GetFriendsAsync), "session-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetFriendRequestsAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new[] { new PendingFriendRequest() };
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            var result = await client.GetFriendRequestsAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(FriendClient.GetFriendRequestsAsync), "session-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task AcceptFriendRequestAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            await client.AcceptFriendRequestAsync("session-1", 17);

            Assert.AreSequenceEqual(
                new object[] { nameof(FriendClient.AcceptFriendRequestAsync), "session-1", 17, 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RejectFriendRequestAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            await client.RejectFriendRequestAsync("session-1", 17);

            Assert.AreSequenceEqual(
                new object[] { nameof(FriendClient.RejectFriendRequestAsync), "session-1", 17, 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RemoveFriendAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            await client.RemoveFriendAsync("session-1", 22);

            Assert.AreSequenceEqual(
                new object[] { nameof(FriendClient.RemoveFriendAsync), "session-1", 22, 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow("leo@example.test", true)]
        [DataRow("LEOCODE1", false)]
        public async Task SendFriendRequestAsync_PassesIdentifierAndLookupMode(string identifier, bool byEmail)
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            await client.SendFriendRequestAsync("session-1", identifier, byEmail);

            Assert.AreSequenceEqual(new object[] { nameof(FriendClient.SendFriendRequestAsync), "session-1",
                identifier, byEmail, 1, 0 }, service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetFriendsAsync_NoFriends_PreservesEmptyList()
        {
            var service = new RecordingService { Response = Array.Empty<Friend>() };
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            Assert.IsEmpty(await client.GetFriendsAsync("session-1"));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetFriendRequestsAsync_NoPendingRequests_PreservesEmptyList()
        {
            var service = new RecordingService { Response = Array.Empty<PendingFriendRequest>() };
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            Assert.IsEmpty(await client.GetFriendRequestsAsync("session-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task SendFriendRequestAsync_ServerRejectsRequest_PropagatesFault()
        {
            var service = new RecordingService { OperationError = new FaultException("Request already pending.") };
            var channel = new RecordingChannel();
            var client = new FriendClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(
                () => client.SendFriendRequestAsync("session-1", "LEOCODE1", false));
        }
    }
}
