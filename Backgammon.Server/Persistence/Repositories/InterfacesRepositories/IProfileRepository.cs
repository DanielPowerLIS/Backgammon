using System.Collections.Generic;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    internal interface IProfileRepository
    {
        Task<List<Profile>> GetAllProfilesAsync();

        Task<Profile> GetFullProfileAsync(int profileId);

        Task<List<Avatar>> GetAvatarsAsync();

        Task ChangeAvatarAsync(int profileId, int idAvatar);

        Task UpdateDescriptionAsync(int profileId, string description);

        byte[] GetAvatarBytes(int profileId);
    }
}
