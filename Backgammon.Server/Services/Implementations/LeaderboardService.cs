using System;
using System.Collections.Generic;
using System.Data.Entity.Core;
using System.Data.SqlClient;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.Services.Contracts;
using Backgammon.Server.Services.Data.Accounts;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Logging;

namespace Backgammon.Server.Services.Implementations
{
    public class LeaderboardService : ILeaderboardService
    {
        private readonly Func<Task<List<Profile>>> _getAllProfiles;

        private static readonly IApplicationLogger ApplicationLogger =
            new Log4NetApplicationLogger(typeof(LeaderboardService));

        public LeaderboardService()
            : this(new ProfileRepository().GetAllProfilesAsync)
        {
        }

        internal LeaderboardService(Func<Task<List<Profile>>> getAllProfiles)
        {
            _getAllProfiles = getAllProfiles;
        }

        public PlayerStanding[] GetLeaderboard()
        {
            List<Profile> playerProfiles = GetProfiles();

            PlayerStanding[] leaderboardEntries = playerProfiles
                .OrderByDescending(playerProfile => playerProfile.Wins)
                .Select(CreatePlayerStanding)
                .ToArray();

            return leaderboardEntries;
        }

        private List<Profile> GetProfiles()
        {
            try
            {
                return _getAllProfiles().GetAwaiter().GetResult();
            }
            catch (EntityException entityException)
            {
                ApplicationLogger.LogError(entityException,
                    "An Entity Framework failure prevented the leaderboard from loading.");

                throw CreateLeaderboardFault(ErrorCodes.ServiceUnavailable);
            }
            catch (SqlException databaseException)
            {
                ApplicationLogger.LogError(databaseException,
                    "A SQL Server failure prevented the leaderboard from loading.");

                throw CreateLeaderboardFault(ErrorCodes.ServiceUnavailable);
            }
        }

        private FaultException<LeaderboardFault> CreateLeaderboardFault(string errorCode)
        {
            var leaderboardFault = new LeaderboardFault
            {
                ErrorCode = errorCode
            };

            var faultException = new FaultException<LeaderboardFault>(leaderboardFault);

            return faultException;
        }

        private PlayerStanding CreatePlayerStanding(Profile playerProfile)
        {
            var leaderboardEntry = new PlayerStanding
            {
                Username = playerProfile.Username,
                Wins = playerProfile.Wins,
                Points = playerProfile.Points,
                AvatarId = playerProfile.IdAvatarFK
            };

            return leaderboardEntry;
        }
    }
}
