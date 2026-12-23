using System.ServiceModel;

using Backgammon.Server.Services.Data.Lobby;


namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface ILobbyService
    {
        [OperationContract]
        [FaultContract(typeof(LobbyFault))]
        void LeaveLobby(string sessionId, string roomId);

        [OperationContract]
        [FaultContract(typeof(LobbyFault))]
        void KickGuest(string sessionId, string roomId);
    }
}