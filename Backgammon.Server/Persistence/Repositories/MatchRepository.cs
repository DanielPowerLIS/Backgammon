using System;
using System.Data.Entity;
using System.Linq;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.Services.Data.Match;

using PersistenceAccount = Backgammon.Server.Persistence.Data.Account;

namespace Backgammon.Server.Persistence.Repositories
{
    internal class MatchRepository : IMatchRepository
    {
        private const int VictoryBonus = 100;
        private readonly Func<IBackgammonDataContext> _openContext;

        public MatchRepository()
            : this(() => new BackgammonEntities())
        {
        }

        internal MatchRepository(Func<IBackgammonDataContext> openContext)
        {
            _openContext = openContext;
        }

        public int SaveWinner(CompletedMatch completedMatch)
        {
            if (completedMatch == null)
            {
                throw new ArgumentNullException(nameof(completedMatch));
            }

            if (completedMatch.WinnerProfileId <= 0)
            {
                return 0;
            }

            int earnedPoints = checked(completedMatch.SharedPot + VictoryBonus);

            using (IBackgammonDataContext databaseContext = _openContext())
            using (var transaction = databaseContext.BeginTransaction())
            {
                Match existingMatch = databaseContext.Matches
                    .AsNoTracking()
                    .FirstOrDefault(match => match.MatchId == completedMatch.MatchId);

                if (existingMatch != null)
                {
                    transaction.Commit();
                    return existingMatch.WinnerPoints;
                }

                PersistenceAccount winnerAccount = FindWinnerAccount(databaseContext, completedMatch.WinnerProfileId);

                winnerAccount.Profile.Points = checked(winnerAccount.Profile.Points + earnedPoints);
                winnerAccount.Profile.Wins = checked(winnerAccount.Profile.Wins + 1);
                Match savedMatch = CreateMatch(
                    completedMatch,
                    winnerAccount.IdAccountPK,
                    earnedPoints);
                databaseContext.Matches.Add(savedMatch);
                databaseContext.SaveChanges();
                transaction.Commit();

                return earnedPoints;
            }
        }

        private static PersistenceAccount FindWinnerAccount(IBackgammonDataContext databaseContext, int winnerProfileId)
        {
            PersistenceAccount winnerAccount = databaseContext.Accounts.Include(account => account.Profile)
                .FirstOrDefault(account => account.IdProfileFK == winnerProfileId);
            if (winnerAccount == null)
            {
                throw new InvalidOperationException("Winner account was not found.");
            }
            return winnerAccount;
        }

        private static Match CreateMatch(CompletedMatch completedMatch, int winnerAccountId, int earnedPoints)
        {
            Match match = new Match
            {
                StartTime = completedMatch.StartedAtUtc,
                EndTime = completedMatch.EndedAtUtc,
                WinnerPlayer = winnerAccountId,
                WinnerPoints = earnedPoints,
                MatchId = completedMatch.MatchId
            };

            return match;
        }
    }
}
