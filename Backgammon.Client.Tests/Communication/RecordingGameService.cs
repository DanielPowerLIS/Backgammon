using System;
using System.Threading.Tasks;

using Backgammon.Client.GameReference;

namespace Backgammon.Client.Tests.Communication
{
    internal sealed class RecordingGameService : RecordedServiceCall, IGameService
    {
        Task<GameReference.MatchState> IGameService.GetMatchStateAsync(string sessionId, string roomId, string matchId)
        {
            return Respond<GameReference.MatchState>(nameof(IGameService.GetMatchStateAsync), sessionId, roomId, matchId);
        }

        GameReference.MatchState IGameService.GetMatchState(string sessionId, string roomId, string matchId) => throw new NotSupportedException();

        Task<GameReference.MatchPreparation> IGameService.GetMatchPreparationAsync(string sessionId, string roomId, string matchId)
        {
            return Respond<GameReference.MatchPreparation>(nameof(IGameService.GetMatchPreparationAsync), sessionId, roomId, matchId);
        }

        GameReference.MatchPreparation IGameService.GetMatchPreparation(string sessionId, string roomId, string matchId) => throw new NotSupportedException();

        Task<GameReference.MatchPreparation> IGameService.RegisterPlayerReadyAsync(string sessionId, string roomId, string matchId)
        {
            return Respond<GameReference.MatchPreparation>(nameof(IGameService.RegisterPlayerReadyAsync), sessionId, roomId, matchId);
        }

        GameReference.MatchPreparation IGameService.RegisterPlayerReady(string sessionId, string roomId, string matchId) => throw new NotSupportedException();

        Task<GameReference.MatchPreparation> IGameService.RollOpeningDieAsync(string sessionId, GameReference.PlayerOpeningRoll playerRoll)
        {
            return Respond<GameReference.MatchPreparation>(nameof(IGameService.RollOpeningDieAsync), sessionId, playerRoll);
        }

        GameReference.MatchPreparation IGameService.RollOpeningDie(string sessionId, GameReference.PlayerOpeningRoll playerRoll) => throw new NotSupportedException();

        Task<GameReference.MatchState> IGameService.RollDiceAsync(string sessionId, GameReference.PlayerTurn playerRoll)
        {
            return Respond<GameReference.MatchState>(nameof(IGameService.RollDiceAsync), sessionId, playerRoll);
        }

        GameReference.MatchState IGameService.RollDice(string sessionId, GameReference.PlayerTurn playerRoll) => throw new NotSupportedException();

        Task<GameReference.MatchState> IGameService.MoveCheckerAsync(string sessionId, GameReference.PlayerCheckerMove playerMove)
        {
            return Respond<GameReference.MatchState>(nameof(IGameService.MoveCheckerAsync), sessionId, playerMove);
        }

        GameReference.MatchState IGameService.MoveChecker(string sessionId, GameReference.PlayerCheckerMove playerMove) => throw new NotSupportedException();

        Task<GameReference.MatchState> IGameService.UndoCheckerMoveAsync(string sessionId, GameReference.PlayerTurn playerTurn)
        {
            return Respond<GameReference.MatchState>(nameof(IGameService.UndoCheckerMoveAsync), sessionId, playerTurn);
        }

        GameReference.MatchState IGameService.UndoCheckerMove(string sessionId, GameReference.PlayerTurn playerTurn) => throw new NotSupportedException();

        Task<GameReference.MatchState> IGameService.ConfirmTurnAsync(string sessionId, GameReference.PlayerTurn playerTurn)
        {
            return Respond<GameReference.MatchState>(nameof(IGameService.ConfirmTurnAsync), sessionId, playerTurn);
        }

        GameReference.MatchState IGameService.ConfirmTurn(string sessionId, GameReference.PlayerTurn playerTurn) => throw new NotSupportedException();
    }
}
