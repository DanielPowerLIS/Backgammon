using System.ServiceModel;

using Backgammon.Server.Services.Data.Accounts;

namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IAuthenticationService
    {
        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        Verification SignIn(Credentials playerCredentials);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        [FaultContract(typeof(AuthenticationFault))]
        PlayerSession ConfirmVerification(string verificationId, string code);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        [FaultContract(typeof(AuthenticationFault))]
        Verification ResendVerification(string verificationId);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        void CancelVerification(string verificationId);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        Verification RequestPasswordChange(
            string sessionId, string currentPassword, string newPassword);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        void ConfirmPasswordChange(
            string sessionId, string verificationId, string code);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        Verification ResendPasswordChangeVerification(
            string sessionId, string verificationId);

        [OperationContract]
        [FaultContract(typeof(AuthenticationFault))]
        [FaultContract(typeof(VerificationFault))]
        void CancelPasswordChangeVerification(
            string sessionId, string verificationId);
    }
}
