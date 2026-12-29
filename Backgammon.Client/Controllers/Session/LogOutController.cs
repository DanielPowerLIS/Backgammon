using System.Threading.Tasks;

using Backgammon.Client.AuthenticationReference;
using Backgammon.Client.Communication;

namespace Backgammon.Client.Controllers.Session
{
    internal class LogOutController
    {
        private readonly LogOutClient _logOutClient;

        public LogOutController()
            : this(new LogOutClient())
        {
        }

        internal LogOutController(LogOutClient logOutClient)
        {
            _logOutClient = logOutClient;
        }

        public async Task LogOutAsync()
        {
            PlayerSession playerSession = PlayerSessionContext.GetSession();

            try
            {
                await _logOutClient.LogOutAsync(playerSession.SessionId);
            }
            finally
            {
                PlayerSessionContext.ClearSession();
            }
        }
    }
}
