using System.Threading.Tasks;

using Backgammon.Client.ChatReference;

namespace Backgammon.Client.Communication
{
    internal interface IChatClient
    {
        bool IsOpen { get; }

        void Open();

        ChatMessage[] JoinLobbyChat(string sessionId, string roomId);

        Task SendMessageAsync(string sessionId, string roomId, string message);

        void LeaveLobbyChat(string sessionId, string roomId);

        void Close();

        void Abort();
    }
}
