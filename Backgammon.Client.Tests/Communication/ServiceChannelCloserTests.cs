using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.FriendReference;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class ServiceChannelCloserTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task InvokeAsync_ResultReceived_ClosesChannelWithoutAborting()
        {
            var reply = new[] { new Friend() };
            var service = new RecordingService { Response = reply };
            var channel = new RecordingChannel();

            Friend[] result = await ServiceChannelCloser.InvokeAsync<IFriendService, Friend[]>(
                () => (service, channel), target => target.GetFriendsAsync("session-1"));

            Assert.AreEqual((reply, 1, 0, CommunicationState.Closed),
                (result, channel.CloseAttempts, channel.AbortCalls, channel.State));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task InvokeAsync_VoidOperationCompletes_ClosesChannelWithoutAborting()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();

            await ServiceChannelCloser.InvokeAsync<IFriendService>(
                () => (service, channel), target => target.RemoveFriendAsync("session-1", 22));

            Assert.AreEqual((1, 0, CommunicationState.Closed),
                (channel.CloseAttempts, channel.AbortCalls, channel.State));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(true)]
        [DataRow(false)]
        public async Task InvokeAsync_TransportErrorAfterReply_PreservesReplyAndAborts(bool timeout)
        {
            var reply = new[] { new Friend() };
            var service = new RecordingService { Response = reply };
            var channel = new RecordingChannel { CloseError = CreateCloseError(timeout) };

            Friend[] result = await ServiceChannelCloser.InvokeAsync<IFriendService, Friend[]>(
                () => (service, channel), target => target.GetFriendsAsync("session-1"));

            Assert.AreEqual((reply, 1, 1, CommunicationState.Closed),
                (result, channel.CloseAttempts, channel.AbortCalls, channel.State));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(true)]
        [DataRow(false)]
        public async Task InvokeAsync_TransportErrorAfterVoidOperation_AbortsAndCompletes(bool timeout)
        {
            var service = new RecordingService();
            var channel = new RecordingChannel { CloseError = CreateCloseError(timeout) };

            await ServiceChannelCloser.InvokeAsync<IFriendService>(
                () => (service, channel), target => target.RemoveFriendAsync("session-1", 22));

            Assert.AreEqual((1, 1, CommunicationState.Closed),
                (channel.CloseAttempts, channel.AbortCalls, channel.State));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(CommunicationState.Opened, 1)]
        [DataRow(CommunicationState.Faulted, 1)]
        [DataRow(CommunicationState.Closed, 0)]
        public async Task InvokeAsync_OperationFaults_AbortsOnlyWhenChannelIsOpen(CommunicationState state, int expectedAborts)
        {
            var service = new RecordingService { OperationError = new CommunicationException("Connection dropped.") };
            var channel = new RecordingChannel { State = state };

            try
            {
                await ServiceChannelCloser.InvokeAsync<IFriendService, Friend[]>(
                    () => (service, channel), target => target.GetFriendsAsync("session-1"));
            }
            catch (CommunicationException)
            {
            }

            Assert.AreEqual((0, expectedAborts), (channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task InvokeAsync_VoidOperationFaults_SkipsGracefulCloseAndAborts()
        {
            var service = new RecordingService { OperationError = new FaultException("Request rejected.") };
            var channel = new RecordingChannel();

            try
            {
                await ServiceChannelCloser.InvokeAsync<IFriendService>(
                    () => (service, channel), target => target.RemoveFriendAsync("session-1", 22));
            }
            catch (FaultException)
            {
            }

            Assert.AreEqual((0, 1), (channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task InvokeAsync_UnexpectedCloseFailure_PropagatesError()
        {
            var service = new RecordingService { Response = Array.Empty<Friend>() };
            var channel = new RecordingChannel { CloseError = new InvalidOperationException("Close failed.") };

            Task<Friend[]> Invoke()
            {
                return ServiceChannelCloser.InvokeAsync<IFriendService, Friend[]>(
                    () => (service, channel), target => target.GetFriendsAsync("session-1"));
            }

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(Invoke);
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task InvokeAsync_ConnectionFactoryFails_PropagatesError()
        {
            (IFriendService Service, ICommunicationObject Channel) Connect()
            {
                throw new EndpointNotFoundException("Test endpoint is missing.");
            }
            Task<Friend[]> Invoke()
            {
                return ServiceChannelCloser.InvokeAsync<IFriendService, Friend[]>(
                    Connect, target => target.GetFriendsAsync("session-1"));
            }

            await Assert.ThrowsExactlyAsync<EndpointNotFoundException>(Invoke);
        }

        private static Exception CreateCloseError(bool timeout)
        {
            if (timeout)
            {
                return new TimeoutException("Service channel timed out while closing.");
            }

            return new CommunicationException("Service channel disconnected while closing.");
        }
    }
}
