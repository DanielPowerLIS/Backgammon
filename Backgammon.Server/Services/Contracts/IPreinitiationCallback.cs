using System.ServiceModel;

using Backgammon.Server.Services.Data.Lobby;


namespace Backgammon.Server.Services.Contracts
{
    public interface IPreinitiationCallback
    {
        [OperationContract(IsOneWay = true)]
        void OnLobbyUpdated(Lobby lobby);

        [OperationContract(IsOneWay = true)]
        void OnCloseLobby(bool wasKicked, LobbyCloseReason reason);

        [OperationContract(IsOneWay = true)]
        void OnMatchStarted(string roomId, string matchId);
    }
}
