using System;
using System.Security.Cryptography;
using System.ServiceModel;

using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.Services.Manager;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class GuestAccessService : IGuestAccessService
    {
        private readonly Func<PlayerSession> _createGuestSession;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(GuestAccessService));

        public GuestAccessService()
            : this(new PlayerSessionManager().CreateGuestSession)
        {
        }

        internal GuestAccessService(Func<PlayerSession> createGuestSession)
        {
            _createGuestSession = createGuestSession;
        }

        public PlayerSession AccessAsGuest()
        {
            try
            {
                PlayerSession guestSession = _createGuestSession();

                ApplicationLogger.LogInformation("Guest {0} accessed the game.", guestSession.Username);

                return guestSession;
            }
            catch (CryptographicException cryptographicException)
            {
                ApplicationLogger.LogError(cryptographicException,
                    "A cryptographic failure prevented guest access from completing.");

                throw CreateGuestAccessFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private FaultException<GuestAccessFault> CreateGuestAccessFault(string errorCode)
        {
            var guestAccessFault = new GuestAccessFault
            {
                ErrorCode = errorCode
            };

            var faultException =
                new FaultException<GuestAccessFault>(guestAccessFault);

            return faultException;
        }
    }
}
