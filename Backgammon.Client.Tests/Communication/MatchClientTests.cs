using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.MatchReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class MatchClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task FindActiveMatchAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchSession();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));

            var result = await client.FindActiveMatchAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(MatchClient.FindActiveMatchAsync), "session-1", reply, CommunicationState.Closed },
                service.Call.Concat(new object[] { result, channel.State }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task StartMatchAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchSession();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));

            var result = await client.StartMatchAsync("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(MatchClient.StartMatchAsync), "session-1", "room-1", reply, CommunicationState.Closed },
                service.Call.Concat(new object[] { result, channel.State }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task JoinMatchAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new MatchSession();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));

            var result = await client.JoinMatchAsync("session-1", "room-1", "match-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(MatchClient.JoinMatchAsync), "session-1", "room-1", "match-1", reply, CommunicationState.Closed },
                service.Call.Concat(new object[] { result, channel.State }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task FindActiveMatchAsync_NoPendingMatch_PreservesNull()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));

            Assert.IsNull(await client.FindActiveMatchAsync("session-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task FindActiveMatchAsync_ConnectionFails_AbortsChannel()
        {
            var failure = new CommunicationException("Connection dropped.");
            var service = new RecordingRoomServices { OperationError = failure };
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));
            CommunicationException reportedError = null;

            try
            {
                await client.FindActiveMatchAsync("session-1");
            }
            catch (CommunicationException exception)
            {
                reportedError = exception;
            }

            Assert.AreEqual((failure, 0, 1), (reportedError, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task JoinMatchAsync_MatchWasRemoved_PropagatesServiceFault()
        {
            var service = new RecordingRoomServices { OperationError = new FaultException("Match unavailable.") };
            var channel = new RecordingChannel();
            var client = new MatchClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.JoinMatchAsync("session-1", "room-1", "match-1"));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task StartMatchAsync_CloseTimesOut_PreservesMatchSession()
        {
            var reply = new MatchSession();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel { CloseError = new TimeoutException() };
            var client = new MatchClient(() => (service, channel));

            var result = await client.StartMatchAsync("session-1", "room-1");

            Assert.AreEqual((reply, 1), (result, channel.AbortCalls));
        }
    }
}
