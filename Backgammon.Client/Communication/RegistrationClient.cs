using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Communication
{
    internal class RegistrationClient
    {
        private static readonly string EndpointConfigurationName =
            "NetTcpBinding_IRegistrationService";

        public async Task<VerificationRequest> RegisterAccountAsync(Account accountInformation)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest verificationRequest =
                    await serviceClient.RegisterAccountAsync(accountInformation);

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

        public async Task ConfirmRegistrationAsync(string requestId, string code)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.ConfirmRegistrationAsync(requestId, code);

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

        public async Task<VerificationRequest> ResendRegistrationVerificationAsync(string requestId)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                VerificationRequest verificationRequest =
                    await serviceClient.ResendRegistrationVerificationAsync(requestId);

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

        public async Task CancelRegistrationVerificationAsync(string requestId)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelRegistrationVerificationAsync(requestId);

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
