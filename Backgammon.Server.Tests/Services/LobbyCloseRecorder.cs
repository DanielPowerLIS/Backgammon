using System.Collections.Generic;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Lobby;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class LobbyCloseRecorder : IPreinitiationCallback
    {
        public List<LobbyCloseReason> CloseReasons { get; } = new List<LobbyCloseReason>();

        public List<int> UpdatedGuestPlayerIds { get; } = new List<int>();

        public void OnCloseLobby(bool wasKicked, LobbyCloseReason reason)
        {
            CloseReasons.Add(reason);
        }

        public void OnLobbyUpdated(Lobby lobby)
        {
            UpdatedGuestPlayerIds.Add(lobby.GuestPlayerId);
        }

        public void OnMatchStarted(string roomId, string matchId)
        {
        }
    }
}
