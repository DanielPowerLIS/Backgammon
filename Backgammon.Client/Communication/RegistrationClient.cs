using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Communication
{
    internal class RegistrationClient : IVerificationRegistrationClient
    {
        private static readonly string EndpointConfigurationName =
            "NetTcpBinding_IRegistrationService";

        public async Task<Verification> RegisterAccountAsync(Account accountInformation)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification =
                    await serviceClient.RegisterAccountAsync(accountInformation);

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

        public async Task ConfirmRegistrationAsync(string verificationId, string code)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.ConfirmRegistrationAsync(verificationId, code);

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

        public async Task<Verification> ResendRegistrationVerificationAsync(string verificationId)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                Verification verification =
                    await serviceClient.ResendRegistrationVerificationAsync(verificationId);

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

        public async Task CancelRegistrationVerificationAsync(string verificationId)
        {
            var serviceClient = new RegistrationServiceClient(EndpointConfigurationName);

            ICommunicationObject communicationChannel = serviceClient;

            try
            {
                await serviceClient.CancelRegistrationVerificationAsync(verificationId);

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
