using System.Threading.Tasks;

using Backgammon.Client.RegistrationReference;

namespace Backgammon.Client.Communication
{
    internal interface IVerificationRegistrationClient
    {
        Task ConfirmRegistrationAsync(string verificationId, string code);

        Task<Verification> ResendRegistrationVerificationAsync(string verificationId);

        Task CancelRegistrationVerificationAsync(string verificationId);
    }
}
