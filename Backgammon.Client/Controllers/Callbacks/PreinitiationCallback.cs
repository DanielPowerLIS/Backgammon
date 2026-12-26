using Backgammon.Client.Controllers.Lobby;
using Backgammon.Client.PreinitiationReference;

using PreinitiationLobby = Backgammon.Client.PreinitiationReference.Lobby;

namespace Backgammon.Client.Controllers.Callbacks
{
    internal class PreinitiationCallback : IPreinitiationServiceCallback
    {
        public void OnLobbyUpdated(PreinitiationLobby lobby)
        {
            LobbyContext.SaveLobby(lobby);
        }

        public void OnCloseLobby(bool wasKicked)
        {
            LobbyContext.CloseLobby(wasKicked);
        }

        public void OnMatchStarted(string roomId, string matchId)
        {
            LobbyContext.RegisterMatchStarted(roomId, matchId);
        }
    }
}
