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
        VerificationRequest RegisterAccount(Account accountInformation);

        [OperationContract]
        [FaultContract(typeof(RegistrationFault))]
        [FaultContract(typeof(VerificationFault))]
        void ConfirmRegistration(string requestId, string code);

        [OperationContract]
        [FaultContract(typeof(RegistrationFault))]
        [FaultContract(typeof(VerificationFault))]
        VerificationRequest ResendRegistrationVerification(string requestId);

        [OperationContract]
        [FaultContract(typeof(VerificationFault))]
        void CancelRegistrationVerification(string requestId);
    }
}
