using System.ServiceModel;

using Backgammon.Server.Services.Data.Accounts;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IRegistrationService
    {
        [OperationContract]
        [FaultContract(typeof(RegistrationFault))]
        [FaultContract(typeof(VerificationFault))]
        Verification RegisterAccount(Account accountInformation);

        [OperationContract]
        [FaultContract(typeof(RegistrationFault))]
        [FaultContract(typeof(VerificationFault))]
        void ConfirmRegistration(string verificationId, string code);

        [OperationContract]
        [FaultContract(typeof(RegistrationFault))]
        [FaultContract(typeof(VerificationFault))]
        Verification ResendRegistrationVerification(string verificationId);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        void CancelRegistrationVerification(string verificationId);
    }
}
