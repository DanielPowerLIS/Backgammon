

using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Client.MatchReference;

namespace Backgammon.Client.Communication
{
    internal class MatchClient
    {
        private const string EndpointConfigurationName = "NetTcpBinding_IMatchService";

        public async Task<MatchSession> FindActiveMatchAsync(string sessionId)
        {
            var serviceClient = new MatchServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationObject = serviceClient;

            try
            {
                MatchSession matchSession = await serviceClient.FindActiveMatchAsync(sessionId);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationObject);

                return matchSession;
            }
            finally
            {
                if (communicationObject.State != CommunicationState.Closed)
                {
                    communicationObject.Abort();
                }
            }
        }

        public async Task<MatchSession> StartMatchAsync(string sessionId, string roomId)
        { 
            var serviceClient = new MatchServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationObject = serviceClient;

            try
            {
                MatchSession matchSession = await serviceClient.StartMatchAsync(sessionId, roomId);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationObject);

                return matchSession;
            }
            finally
            { 
                if (communicationObject.State != CommunicationState.Closed)
                {
                    communicationObject.Abort();
                }
            }
        }

        public async Task<MatchSession> JoinMatchAsync(string sessionId, string roomId, string matchId)
        {
            var serviceClient = new MatchServiceClient(EndpointConfigurationName);
            ICommunicationObject communicationObject = serviceClient;

            try
            {
                MatchSession matchSession = await serviceClient.JoinMatchAsync(sessionId, roomId, matchId);

                await ServiceChannelCloser.CloseAfterResponseAsync(communicationObject);

                return matchSession;
            }
            finally
            {
                if (communicationObject.State != CommunicationState.Closed)
                {
                    communicationObject.Abort();
                }
            }
        }

    }
}
