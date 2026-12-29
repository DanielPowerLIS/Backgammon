using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Backgammon.Client.Communication;
using Backgammon.Client.InvitationReference;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class InvitationClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task RegisterAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new InvitationClient(service, channel);

            await client.RegisterAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(InvitationClient.RegisterAsync), "session-1" },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UnregisterAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new InvitationClient(service, channel);

            await client.UnregisterAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(InvitationClient.UnregisterAsync), "session-1" },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task SendInvitationAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new InvitationClient(service, channel);

            await client.SendInvitationAsync("session-1", "room-1", 42);

            Assert.AreSequenceEqual(
                new object[] { nameof(InvitationClient.SendInvitationAsync), "session-1", "room-1", 42 },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task AcceptInvitationAsync_SuccessfulRequest_ReturnsReplyForSubmittedArguments()
        {
            var reply = "room-1";
            var service = new RecordingRoomServices { Response = reply };
            var channel = new RecordingChannel();
            var client = new InvitationClient(service, channel);

            var result = await client.AcceptInvitationAsync("session-1", "invitation-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(InvitationClient.AcceptInvitationAsync), "session-1", "invitation-1", reply },
                service.Call.Concat(new object[] { result }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RejectInvitationAsync_SuccessfulRequest_SendsRequestedOperation()
        {
            var service = new RecordingRoomServices();
            var channel = new RecordingChannel();
            var client = new InvitationClient(service, channel);

            await client.RejectInvitationAsync("session-1", "invitation-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(InvitationClient.RejectInvitationAsync), "session-1", "invitation-1" },
                service.Call);
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task AcceptInvitationAsync_NoRoomReturned_PreservesNull()
        {
            var client = new InvitationClient(new RecordingRoomServices(), new RecordingChannel());

            Assert.IsNull(await client.AcceptInvitationAsync("session-1", "invitation-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task AcceptInvitationAsync_InvitationExpired_PropagatesFault()
        {
            var service = new RecordingRoomServices { OperationError = new FaultException("Invitation expired.") };
            var client = new InvitationClient(service, new RecordingChannel());

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.AcceptInvitationAsync("session-1", "invitation-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RegisterAsync_ConnectionFails_PropagatesCommunicationError()
        {
            var service = new RecordingRoomServices { OperationError = new CommunicationException("Connection dropped.") };
            var client = new InvitationClient(service, new RecordingChannel());

            await Assert.ThrowsExactlyAsync<CommunicationException>(() => client.RegisterAsync("session-1"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public void Close_HealthyCallbackChannel_Closes()
        {
            var channel = new RecordingChannel();
            var client = new InvitationClient(new RecordingRoomServices(), channel);

            client.Close();

            Assert.AreEqual(CommunicationState.Closed, channel.State);
        }
    }
}
