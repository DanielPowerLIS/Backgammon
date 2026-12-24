using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    internal interface IMatchRepository
    {
        void SaveWinner(CompletedMatch completedMatch);
    }
}
