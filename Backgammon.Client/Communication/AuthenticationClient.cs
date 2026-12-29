using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;

namespace Backgammon.Client.Communication
{
    internal class AuthenticationClient : IVerificationAuthenticationClient
    {
        private static readonly string EndpointConfigurationName =
            "NetTcpBinding_IAuthenticationService";

        public async Task<Verification> SignInAsync(Credentials playerCredentials)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification = await serviceClient.SignInAsync(playerCredentials);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return verification;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<PlayerSession> ConfirmVerificationAsync(string verificationId, string code)
        {
            var serviceClient =  new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                PlayerSession playerSession =  await serviceClient.ConfirmVerificationAsync(verificationId, code);

                await ServiceChannelCloser.CloseChannelAsync( communicationChannel);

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

        public async Task<Verification> ResendVerificationAsync(string verificationId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification = await serviceClient.ResendVerificationAsync(verificationId);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return verification;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task CancelVerificationAsync(string verificationId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelVerificationAsync(verificationId);
                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<Verification> RequestPasswordChangeAsync(
            string sessionId, string currentPassword, string newPassword)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification = await serviceClient.RequestPasswordChangeAsync(
                    sessionId, currentPassword, newPassword);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return verification;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task ConfirmPasswordChangeAsync(string sessionId, string verificationId, string code)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.ConfirmPasswordChangeAsync(sessionId, verificationId, code);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task<Verification> ResendPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification =
                    await serviceClient.ResendPasswordChangeVerificationAsync(sessionId, verificationId);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);

                return verification;
            }
            finally
            {
                if (communicationChannel.State != CommunicationState.Closed)
                {
                    communicationChannel.Abort();
                }
            }
        }

        public async Task CancelPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            var serviceClient = new AuthenticationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelPasswordChangeVerificationAsync(sessionId, verificationId);

                await ServiceChannelCloser.CloseChannelAsync(communicationChannel);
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
