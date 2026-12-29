using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.ChatReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class ChatClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public void JoinLobbyChat_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new[] { new ChatMessage() };
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new ChatClient(service, channel);

            var result = client.JoinLobbyChat("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(ChatClient.JoinLobbyChat), "session-1", "room-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task SendMessageAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new ChatClient(service, channel);

            await client.SendMessageAsync("session-1", "room-1", "Good match");

            Assert.AreSequenceEqual(
                new object[] { nameof(ChatClient.SendMessageAsync), "session-1", "room-1", "Good match" },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void LeaveLobbyChat_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new ChatClient(service, channel);

            client.LeaveLobbyChat("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(ChatClient.LeaveLobbyChat), "session-1", "room-1" },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Open_NewChannel_LeavesClientReadyForChat()
        {
            var channel = new RecordingChannel { State = CommunicationState.Created };
            var client = new ChatClient(new RecordingRoomServices(), channel);

            client.Open();

            Assert.AreEqual((true, 1), (client.IsOpen, channel.OpenCalls));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(CommunicationState.Created)]
        [DataRow(CommunicationState.Closed)]
        [DataRow(CommunicationState.Faulted)]
        public void IsOpen_DisconnectedChannel_ReturnsFalse(CommunicationState state)
        {
            var channel = new RecordingChannel { State = state };
            var client = new ChatClient(new RecordingRoomServices(), channel);

            Assert.IsFalse(client.IsOpen);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void JoinLobbyChat_EmptyHistory_ReturnsEmptyHistory()
        {
            var service = new RecordingRoomServices { Response = Array.Empty<ChatMessage>() };
            var client = new ChatClient(service, new RecordingChannel());

            Assert.IsEmpty(client.JoinLobbyChat("session-1", "room-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void JoinLobbyChat_RejectedRoom_PropagatesServiceFault()
        {
            var service = new RecordingRoomServices { OperationError = new FaultException("Chat room unavailable.") };
            var client = new ChatClient(service, new RecordingChannel());

            Assert.ThrowsExactly<FaultException>(() => client.JoinLobbyChat("session-1", "room-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task SendMessageAsync_ConnectionFails_PropagatesCommunicationError()
        {
            var service = new RecordingRoomServices { OperationError = new CommunicationException("Connection dropped.") };
            var client = new ChatClient(service, new RecordingChannel());

            await Assert.ThrowsExactlyAsync<CommunicationException>(
                () => client.SendMessageAsync("session-1", "room-1", "Good match"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Close_HealthyChannel_ClosesWithoutAborting()
        {
            var channel = new RecordingChannel();
            var client = new ChatClient(new RecordingRoomServices(), channel);

            client.Close();

            Assert.AreEqual((false, 1, 0), (client.IsOpen, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void Close_FaultedChannel_AbortsWithoutGracefulClose()
        {
            var channel = new RecordingChannel { State = CommunicationState.Faulted };
            var client = new ChatClient(new RecordingRoomServices(), channel);

            client.Close();

            Assert.AreEqual((false, 0, 1), (client.IsOpen, channel.CloseAttempts, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void Open_ConnectionTimesOut_PropagatesTimeout()
        {
            var channel = new RecordingChannel { State = CommunicationState.Created, OpenError = new TimeoutException() };
            var client = new ChatClient(new RecordingRoomServices(), channel);

            Assert.ThrowsExactly<TimeoutException>(client.Open);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Abort_OpenChannel_AbortsWithoutGracefulClose()
        {
            var channel = new RecordingChannel();
            var client = new ChatClient(new RecordingRoomServices(), channel);

            client.Abort();

            Assert.AreEqual((false, 0, 1), (client.IsOpen, channel.CloseAttempts, channel.AbortCalls));
        }
    }
}
