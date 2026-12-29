using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.RegistrationReference;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class RegistrationClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task RegisterAccountAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var account = new Account();
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            var result = await client.RegisterAccountAsync(account);

            Assert.AreSequenceEqual(
                new object[] { nameof(RegistrationClient.RegisterAccountAsync), account, response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ConfirmRegistrationAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            await client.ConfirmRegistrationAsync("verification-1", "123456");

            Assert.AreSequenceEqual(
                new object[] { nameof(RegistrationClient.ConfirmRegistrationAsync), "verification-1", "123456", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ResendRegistrationVerificationAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            var result = await client.ResendRegistrationVerificationAsync("verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(RegistrationClient.ResendRegistrationVerificationAsync), "verification-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task CancelRegistrationVerificationAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            await client.CancelRegistrationVerificationAsync("verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(RegistrationClient.CancelRegistrationVerificationAsync), "verification-1", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task ResendRegistrationVerificationAsync_NoNewChallengeReturned_PreservesNull()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            Assert.IsNull(await client.ResendRegistrationVerificationAsync("verification-1"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RegisterAccountAsync_ServerRejectsAccount_PropagatesFault()
        {
            var service = new RecordingService { OperationError = new FaultException("Account already registered.") };
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(() => client.RegisterAccountAsync(new Account()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task ConfirmRegistrationAsync_ConnectionTimesOut_PropagatesTimeout()
        {
            var service = new RecordingService { OperationError = new TimeoutException("Service did not reply.") };
            var channel = new RecordingChannel();
            var client = new RegistrationClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<TimeoutException>(() => client.ConfirmRegistrationAsync("verification-1", "123456"));
        }
    }
}
