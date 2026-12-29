using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.ProfileReference;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class ProfileClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetPlayerProfileAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new PlayerProfile();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            var result = await client.GetPlayerProfileAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(ProfileClient.GetPlayerProfileAsync), "session-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetFriendProfileAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new PlayerProfile();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            var result = await client.GetFriendProfileAsync("session-1", 22);

            Assert.AreSequenceEqual(
                new object[] { nameof(ProfileClient.GetFriendProfileAsync), "session-1", 22, response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task GetAvailableAvatarsAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new[] { new Avatar() };
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            var result = await client.GetAvailableAvatarsAsync("session-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(ProfileClient.GetAvailableAvatarsAsync), "session-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ChangeAvatarAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            await client.ChangeAvatarAsync("session-1", 203);

            Assert.AreSequenceEqual(
                new object[] { nameof(ProfileClient.ChangeAvatarAsync), "session-1", 203, 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UpdateDescriptionAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            await client.UpdateDescriptionAsync("session-1", "Ready for a match");

            Assert.AreSequenceEqual(
                new object[] { nameof(ProfileClient.UpdateDescriptionAsync), "session-1", "Ready for a match", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetFriendProfileAsync_NoProfileReturned_PreservesNull()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            Assert.IsNull(await client.GetFriendProfileAsync("session-1", 22));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task GetAvailableAvatarsAsync_NoAvatars_PreservesEmptyList()
        {
            var service = new RecordingService { Response = Array.Empty<Avatar>() };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            Assert.IsEmpty(await client.GetAvailableAvatarsAsync("session-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task ChangeAvatarAsync_ServerRejectsNewAvatar_PropagatesFault()
        {
            var service = new RecordingService { OperationError = new FaultException("Avatar unavailable.") };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.ChangeAvatarAsync("session-1", 203));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task UpdateDescriptionAsync_DroppedConnection_PropagatesCommunicationError()
        {
            var service = new RecordingService { OperationError = new CommunicationException("Connection dropped.") };
            var channel = new RecordingChannel();
            var client = new ProfileClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<CommunicationException>(
                () => client.UpdateDescriptionAsync("session-1", "Ready for a match"));
        }
    }
}
