using System.Threading.Tasks;

namespace Backgammon.Client.Communication
{
    internal interface IInvitationClient
    {
        Task RegisterAsync(string sessionId);

        Task UnregisterAsync(string sessionId);

        Task SendInvitationAsync(string sessionId, string roomId, int friendAccountId);

        Task<string> AcceptInvitationAsync(string sessionId, string invitationId);

        Task RejectInvitationAsync(string sessionId, string invitationId);

        void Close();
    }
}
