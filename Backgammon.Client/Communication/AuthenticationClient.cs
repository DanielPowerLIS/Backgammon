using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;

namespace Backgammon.Client.Communication
{
    internal class AuthenticationClient
    {
        private static readonly string EndpointConfigurationName =
            "NetTcpBinding_IAuthenticationService";

        public async Task<VerificationRequest> SignInAsync(Credentials playerCredentials)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest request = await serviceClient.SignInAsync(playerCredentials);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);

                return request;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<PlayerSession> ConfirmVerificationAsync(string requestId, string code)
        {
            var serviceClient =  new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                PlayerSession playerSession =  await serviceClient.ConfirmVerificationAsync(requestId, code);

                await ServiceChannelCloser.CloseAfterResponseAsync( communicationChannel);

                return playerSession;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<VerificationRequest> ResendVerificationAsync(string requestId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest request = await serviceClient.ResendVerificationAsync(requestId);
                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);

                return request;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task CancelVerificationAsync(string requestId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelVerificationAsync(requestId);
                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<VerificationRequest> RequestPasswordChangeAsync(
            string sessionId, string currentPassword, string newPassword)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest verificationRequest = await serviceClient.RequestPasswordChangeAsync(
                    sessionId, currentPassword, newPassword);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);

                return verificationRequest;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task ConfirmPasswordChangeAsync(string sessionId, string requestId, string code)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.ConfirmPasswordChangeAsync(sessionId, requestId, code);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<VerificationRequest> ResendPasswordChangeVerificationAsync(string sessionId, string requestId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest verificationRequest =
                    await serviceClient.ResendPasswordChangeVerificationAsync(sessionId, requestId);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);

                return verificationRequest;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task CancelPasswordChangeVerificationAsync(string sessionId, string requestId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelPasswordChangeVerificationAsync(sessionId, requestId);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }
    }
}
