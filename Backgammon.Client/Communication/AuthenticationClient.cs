using System;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;

namespace Backgammon.Client.Communication
{
    internal class AuthenticationClient : IVerificationAuthenticationClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IAuthenticationService";
        private readonly Func<(IAuthenticationService Service, ICommunicationObject Channel)> _connect;

        public AuthenticationClient() : this(Connect)
        {
        }

        internal AuthenticationClient(Func<(IAuthenticationService Service, ICommunicationObject Channel)> connect)
        {
            _connect = connect;
        }

        public Task<Verification> SignInAsync(Credentials playerCredentials)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.SignInAsync(playerCredentials));
        }

        public Task<PlayerSession> ConfirmVerificationAsync(string verificationId, string code)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.ConfirmVerificationAsync(verificationId, code));
        }

        public Task<Verification> ResendVerificationAsync(string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.ResendVerificationAsync(verificationId));
        }

        public Task CancelVerificationAsync(string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(_connect, service => service.CancelVerificationAsync(verificationId));
        }

        public Task<Verification> RequestPasswordChangeAsync(string sessionId, string currentPassword, string newPassword)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.RequestPasswordChangeAsync(sessionId, currentPassword, newPassword));
        }

        public Task ConfirmPasswordChangeAsync(string sessionId, string verificationId, string code)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.ConfirmPasswordChangeAsync(sessionId, verificationId, code));
        }

        public Task<Verification> ResendPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.ResendPasswordChangeVerificationAsync(sessionId, verificationId));
        }

        public Task CancelPasswordChangeVerificationAsync(string sessionId, string verificationId)
        {
            return ServiceChannelCloser.InvokeAsync(
                _connect, service => service.CancelPasswordChangeVerificationAsync(sessionId, verificationId));
        }

        private static (IAuthenticationService Service, ICommunicationObject Channel) Connect()
        {
            var client = new AuthenticationServiceClient(EndpointConfigurationName);
            return (client, client);
        }
    }
}
