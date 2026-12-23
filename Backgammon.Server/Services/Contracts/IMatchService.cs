

using System.ServiceModel;

using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Services.Contracts
{
    [ServiceContract]
    public interface IMatchService
    {
        [OperationContract]
        [FaultContract(typeof(MatchFault))]
        MatchSession StartMatch(string sessionId, string roomId);

        [OperationContract]
        [FaultContract(typeof(MatchFault))]
        MatchSession JoinMatch(string sessionId, string roomId, string matchId);

        [OperationContract]
        [FaultContract(typeof(MatchFault))]
        MatchSession FindActiveMatch(string sessionId);

    }
}
