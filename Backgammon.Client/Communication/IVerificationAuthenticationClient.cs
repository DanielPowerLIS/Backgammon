using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;

namespace Backgammon.Client.Communication
{
    internal interface IVerificationAuthenticationClient
    {
        Task<PlayerSession> ConfirmVerificationAsync(string verificationId, string code);

        Task<Verification> ResendVerificationAsync(string verificationId);

        Task CancelVerificationAsync(string verificationId);

        Task ConfirmPasswordChangeAsync(string sessionId, string verificationId, string code);

        Task<Verification> ResendPasswordChangeVerificationAsync(string sessionId, string verificationId);

        Task CancelPasswordChangeVerificationAsync(string sessionId, string verificationId);
    }
}
