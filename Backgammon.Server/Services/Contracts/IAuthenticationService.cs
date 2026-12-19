using System.ServiceModel;
using Backgammon.Server.Services.Data.Accounts;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IAuthenticationService
    {
        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        VerificationRequest SignIn(Credentials playerCredentials);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        [FaultContract(typeof(AuthenticationFault))]
        PlayerSession ConfirmVerification(string requestId, string code);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        [FaultContract(typeof(AuthenticationFault))]
        VerificationRequest ResendVerification(string requestId);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        void CancelVerification(string requestId);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        VerificationRequest RequestPasswordChange(
            string sessionId, string currentPassword, string newPassword);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        void ConfirmPasswordChange(
            string sessionId, string requestId, string code);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        VerificationRequest ResendPasswordChangeVerification(
            string sessionId, string requestId);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        void CancelPasswordChangeVerification(
            string sessionId, string requestId);
    }
}
