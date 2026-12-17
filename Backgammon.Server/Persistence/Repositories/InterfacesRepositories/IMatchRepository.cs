using Backgammon.Server.Services.Data.Match;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    public interface IMatchRepository
    {
        void SaveWinner(CompletedMatch completedMatch);
    }
}
