using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Communication
{
    internal class RegistrationClient : IVerificationRegistrationClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IRegistrationService";
        private readonly Func<(IRegistrationService Service, ICommunicationObject Channel)> _connect;

        public RegistrationClient() : this(Connect)
        {
        }

        internal RegistrationClient(Func<(IRegistrationService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<Verification> RegisterAccountAsync(Account accountInformation)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.RegisterAccountAsync(accountInformation));
        }

        public Task ConfirmRegistrationAsync(string verificationId, string code)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.ConfirmRegistrationAsync(verificationId, code));
        }

        public Task<Verification> ResendRegistrationVerificationAsync(string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.ResendRegistrationVerificationAsync(verificationId));
        }

        public Task CancelRegistrationVerificationAsync(string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.CancelRegistrationVerificationAsync(verificationId));
        }

        private static (IRegistrationService Service, ICommunicationObject Channel) Connect()
        {
            var client = new RegistrationServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
