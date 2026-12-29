using System;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.AuthenticationReference;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Client.Tests.Communication
{
    [TestClass]
    public sealed class AuthenticationClientTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        public async Task SignInAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var credentials = new Credentials();
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            var result = await client.SignInAsync(credentials);

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.SignInAsync), credentials, response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ConfirmVerificationAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new PlayerSession();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            var result = await client.ConfirmVerificationAsync("verification-1", "123456");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.ConfirmVerificationAsync), "verification-1", "123456", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ResendVerificationAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            var result = await client.ResendVerificationAsync("verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.ResendVerificationAsync), "verification-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task CancelVerificationAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            await client.CancelVerificationAsync("verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.CancelVerificationAsync), "verification-1", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task RequestPasswordChangeAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            var result = await client.RequestPasswordChangeAsync("session-1", "previous", "replacement");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.RequestPasswordChangeAsync), "session-1", "previous", "replacement", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ConfirmPasswordChangeAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            await client.ConfirmPasswordChangeAsync("session-1", "verification-1", "123456");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.ConfirmPasswordChangeAsync), "session-1", "verification-1", "123456", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task ResendPasswordChangeVerificationAsync_SuccessfulRequest_SendsArgumentsAndPreservesResponse()
        {
            var response = new Verification();
            var service = new RecordingService { Response = response };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            var result = await client.ResendPasswordChangeVerificationAsync("session-1", "verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.ResendPasswordChangeVerificationAsync), "session-1", "verification-1", response, 1, 0 },
                service.Call.Concat(new object[] { result, channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task CancelPasswordChangeVerificationAsync_SuccessfulRequest_SendsArgumentsAndClosesChannel()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            await client.CancelPasswordChangeVerificationAsync("session-1", "verification-1");

            Assert.AreSequenceEqual(
                new object[] { nameof(AuthenticationClient.CancelPasswordChangeVerificationAsync), "session-1", "verification-1", 1, 0 },
                service.Call.Concat(new object[] { channel.CloseAttempts, channel.AbortCalls }));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task SignInAsync_NoChallengeReturned_PreservesNull()
        {
            var service = new RecordingService();
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            Assert.IsNull(await client.SignInAsync(new Credentials()));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task ConfirmVerificationAsync_ServerRejectsCode_PropagatesFault()
        {
            var service = new RecordingService { OperationError = new FaultException("Verification rejected.") };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<FaultException>(
                () => client.ConfirmVerificationAsync("verification-1", "123456"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task RequestPasswordChangeAsync_ConnectionTimesOut_PropagatesTimeout()
        {
            var service = new RecordingService { OperationError = new TimeoutException("Service did not reply.") };
            var channel = new RecordingChannel();
            var client = new AuthenticationClient(() => (service, channel));

            await Assert.ThrowsExactlyAsync<TimeoutException>(
                () => client.RequestPasswordChangeAsync("session-1", "previous", "replacement"));
        }
    }
}
