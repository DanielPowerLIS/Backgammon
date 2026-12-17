using Backgammon.Server.Services.Data;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    public interface IMatchRepository
    {
        void SaveWinner(CompletedMatch completedMatch);
    }
}
