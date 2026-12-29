using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.GuestAccessReference;
using Backgammon.Client.LeaderboardReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class LobbyAndSessionClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task LeaveLobbyAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new LobbyClient(() => (service, channel));

            await client.LeaveLobbyAsync("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(LobbyClient.LeaveLobbyAsync), "session-1", "room-1", CommunicationState.Closed },
                service.Call.Concat(new object[] { channel.State }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task KickGuestAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new LobbyClient(() => (service, channel));

            await client.KickGuestAsync("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(LobbyClient.KickGuestAsync), "session-1", "room-1", CommunicationState.Closed },
                service.Call.Concat(new object[] { channel.State }));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task KickGuestAsync_PermissionDenied_PropagatesFault()
        {
            var service = new RecordingRoomServices { OperationError = new FaultException("Only the host may remove a guest.") };
            var channel = new RecordingChannel();
            var client = new LobbyClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.KickGuestAsync("session-1", "room-1"));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task LeaveLobbyAsync_CloseFailsAfterReply_AbortsChannel()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel { CloseError = new CommunicationException() };
            var client = new LobbyClient(() => (service, channel));

            await client.LeaveLobbyAsync("session-1", "room-1");

            Assert.AreEqual((1, 1), (channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task AccessAsGuestAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new PlayerSession();
            var service = new RecordingSessionServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new GuestAccessClient(() => (service, channel));

            var result = await client.AccessAsGuestAsync();

            Assert.AreSequenceEqual(
                new object[] { nameof(GuestAccessClient.AccessAsGuestAsync), reply, CommunicationState.Closed },
                service.Call.Concat(new object[] { result, channel.State }));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task AccessAsGuestAsync_ServiceUnavailable_PropagatesFault()
        {
            var service = new RecordingSessionServices { OperationError = new FaultException("Guest access unavailable.") };
            var channel = new RecordingChannel();
            var client = new GuestAccessClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(client.AccessAsGuestAsync);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetLeaderboardAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new[] { new PlayerStanding() };
            var service = new RecordingSessionServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new LeaderboardClient(() => (service, channel));

            var result = await client.GetLeaderboardAsync();

            Assert.AreSequenceEqual(
                new object[] { nameof(LeaderboardClient.GetLeaderboardAsync), reply, CommunicationState.Closed },
                service.Call.Concat(new object[] { result, channel.State }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetLeaderboardAsync_NoPlayers_PreservesEmptyRanking()
        {
            var service = new RecordingSessionServices { Response = Array.Empty<PlayerStanding>() };
            var channel = new RecordingChannel();
            var client = new LeaderboardClient(() => (service, channel));

            Assert.IsEmpty(await client.GetLeaderboardAsync());
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetLeaderboardAsync_NoResponse_PropagatesTimeout()
        {
            var service = new RecordingSessionServices { OperationError = new TimeoutException("Ranking timed out.") };
            var channel = new RecordingChannel();
            var client = new LeaderboardClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<TimeoutException>(client.GetLeaderboardAsync);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task LogOutAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingSessionServices();
            var channel = new RecordingChannel();
            var client = new LogOutClient(() => (service, channel));

            await client.LogOutAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(LogOutClient.LogOutAsync), "session-1", CommunicationState.Closed },
                service.Call.Concat(new object[] { channel.State }));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task LogOutAsync_LostConnection_AbortsChannel()
        {
            var failure = new CommunicationException("Connection dropped.");
            var service = new RecordingSessionServices { OperationError = failure };
            var channel = new RecordingChannel();
            var client = new LogOutClient(() => (service, channel));
            CommunicationException reportedError = null;

            try
            {
                await client.LogOutAsync("session-1");
            }
            catch (CommunicationException exception)
            {
                reportedError = exception;
            }

            Assert.AreEqual((failure, 1), (reportedError, channel.AbortCalls));
        }
    }
}
