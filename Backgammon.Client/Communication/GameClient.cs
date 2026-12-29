using System;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.Threading.Tasks;

using Backgammon.Client.GameReference;

namespace Backgammon.Client.Communication
{
    internal class GameClient : IGameClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IGameService";
        private readonly IGameService _serviceClient;
        private readonly ICommunicationObject _channel;

        public GameClient(InstanceContext callbackContext)
            : this(Connect(callbackContext))
        {
        }

        internal GameClient(InstanceContext callbackContext, Binding binding, EndpointAddress endpoint)
            : this(new GameServiceClient(callbackContext, binding, endpoint))
        {
        }

        private GameClient(GameServiceClient client) : this(client, client)
        {
        }

        internal GameClient(IGameService serviceClient, ICommunicationObject channel)
        {
            _serviceClient = serviceClient;
            _channel = channel;
        }

        public Task<MatchState> GetMatchStateAsync(string sessionId, string roomId, string matchId)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.GetMatchStateAsync(sessionId, roomId, matchId));
        }

        public Task<MatchPreparation> GetMatchPreparationAsync(string sessionId, string roomId, string matchId)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.GetMatchPreparationAsync(sessionId, roomId, matchId));
        }

        public Task<MatchPreparation> RegisterPlayerReadyAsync(string sessionId, string roomId, string matchId)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.RegisterPlayerReadyAsync(sessionId, roomId, matchId));
        }

        public Task<MatchPreparation> RollOpeningDieAsync(string sessionId, PlayerOpeningRoll playerRoll)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.RollOpeningDieAsync(sessionId, playerRoll));
        }

        public Task<MatchState> RollDiceAsync(string sessionId, PlayerTurn playerRoll)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.RollDiceAsync(sessionId, playerRoll));
        }

        public Task<MatchState> MoveCheckerAsync(string sessionId, PlayerCheckerMove playerMove)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.MoveCheckerAsync(sessionId, playerMove));
        }

        public Task<MatchState> UndoCheckerMoveAsync(string sessionId, PlayerTurn playerTurn)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.UndoCheckerMoveAsync(sessionId, playerTurn));
        }

        public Task<MatchState> ConfirmTurnAsync(string sessionId, PlayerTurn playerTurn)
        {
            return ServiceChannelCloser.InvokeDuplexAsync(_channel, () => _serviceClient.ConfirmTurnAsync(sessionId, playerTurn));
        }

        public void Close()
        {
            ServiceChannelCloser.CloseDuplexChannel(_channel);
        }

        public void Abort()
        {
            ServiceChannelCloser.AbortIfNeeded(_channel);
        }

        private static GameServiceClient Connect(InstanceContext callbackContext)
        {
            if (callbackContext == null)
            {
                throw new ArgumentNullException(nameof(callbackContext));
            }

            return new GameServiceClient(callbackContext, EndpointConfigurationName);
        }
    }
}
