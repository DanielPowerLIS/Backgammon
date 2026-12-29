using System.Threading.Tasks;

using Backgammon.Client.GameReference;

namespace Backgammon.Client.Communication
{
    internal interface IGameClient
    {
        Task<MatchState> GetMatchStateAsync(string sessionId, string roomId, string matchId);

        Task<MatchPreparation> GetMatchPreparationAsync(string sessionId, string roomId, string matchId);

        Task<MatchPreparation> RegisterPlayerReadyAsync(string sessionId, string roomId, string matchId);

        Task<MatchPreparation> RollOpeningDieAsync(string sessionId, PlayerOpeningRoll playerRoll);

        Task<MatchState> RollDiceAsync(string sessionId, PlayerTurn playerRoll);

        Task<MatchState> MoveCheckerAsync(string sessionId, PlayerCheckerMove playerMove);

        Task<MatchState> UndoCheckerMoveAsync(string sessionId, PlayerTurn playerTurn);

        Task<MatchState> ConfirmTurnAsync(string sessionId, PlayerTurn playerTurn);

        void Close();

        void Abort();
    }
}
