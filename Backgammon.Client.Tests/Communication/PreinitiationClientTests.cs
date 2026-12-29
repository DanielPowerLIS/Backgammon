using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.PreinitiationReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class PreinitiationClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public void CreateLobby_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new Lobby();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new PreinitiationClient(service, channel);

            var result = client.CreateLobby("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(PreinitiationClient.CreateLobby), "session-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task JoinLobbyAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = new Lobby();
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new PreinitiationClient(service, channel);

            var result = await client.JoinLobbyAsync("session-1", "room-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(PreinitiationClient.JoinLobbyAsync), "session-1", "room-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public void CreateLobby_RejectedResult_ReturnsNullAndKeepsChannel()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new PreinitiationClient(service, channel);

            var reply = client.CreateLobby("session-1");

            Assert.AreEqual(((Lobby)null, CommunicationState.Opened), (reply, channel.State));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public void CreateLobby_FaultedChannel_AbortsAfterFailure()
        {
            var error = new CommunicationException("Room connection dropped.");
            var service = new RecordingRoomServices { OperationError = error };
            var channel = new RecordingChannel { State = CommunicationState.Faulted };
            var client = new PreinitiationClient(service, channel);
            CommunicationException reportedError = null;

            try
            {
                client.CreateLobby("session-1");
            }
            catch (CommunicationException exception)
            {
                reportedError = exception;
            }

            Assert.AreEqual((error, 1), (reportedError, channel.AbortCalls));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task JoinLobbyAsync_ServerRejectsRoom_PropagatesFault()
        {
            var service = new RecordingRoomServices { OperationError = new FaultException("Room is full.") };
            var client = new PreinitiationClient(service, new RecordingChannel());

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.JoinLobbyAsync("session-1", "room-1"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Close_HealthyCallbackChannel_Closes()
        {
            var channel = new RecordingChannel();
            var client = new PreinitiationClient(new RecordingRoomServices(), channel);

            client.Close();

            Assert.AreEqual(CommunicationState.Closed, channel.State);
        }
    }
}
