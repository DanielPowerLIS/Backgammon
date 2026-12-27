using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;

namespace Backgammon.Server.Persistence.Repositories
{
    internal class ProfileRepository : IProfileRepository
    {
        public async Task<List<Profile>> GetAllProfilesAsync()
        {
            using (var databaseContext = new BackgammonEntities())
            {
                List<Profile> allProfiles = await databaseContext.Profiles.AsNoTracking().ToListAsync()
                    .ConfigureAwait(false);

                return allProfiles;
            }
        }

        public async Task<Profile> GetFullProfileAsync(int profileId)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                Profile targetProfile = await databaseContext.Profiles
                    .Include(profile => profile.Avatar)
                    .Include(profile => profile.Accounts)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(profile => profile.IdProfilePK == profileId)
                    .ConfigureAwait(false);

                return targetProfile;
            }
        }

        public async Task<List<Avatar>> GetAvatarsAsync()
        {
            using (var databaseContext = new BackgammonEntities())
            {
                List<Avatar> availableAvatars = await databaseContext.Avatars
                    .AsNoTracking()
                    .ToListAsync()
                    .ConfigureAwait(false);

                return availableAvatars;
            }
        }

        public async Task ChangeAvatarAsync(int profileId, int idAvatar)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                Profile targetProfile = await databaseContext.Profiles
                    .FirstOrDefaultAsync(profile => profile.IdProfilePK == profileId).ConfigureAwait(false);

                if (targetProfile != null)
                {
                    targetProfile.IdAvatarFK = idAvatar;
                    await databaseContext.SaveChangesAsync().ConfigureAwait(false);
                }
            }
        }

        public async Task UpdateDescriptionAsync(int profileId, string description)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                Profile targetProfile = await databaseContext.Profiles
                    .FirstOrDefaultAsync(profile => profile.IdProfilePK == profileId)
                    .ConfigureAwait(false);

                if (targetProfile != null)
                {
                    targetProfile.Description = description;
                    await databaseContext.SaveChangesAsync().ConfigureAwait(false);
                }
            }
        }

        public byte[] GetAvatarBytes(int profileId)
        {
            byte[] avatarBytes;

            using (var databaseContext = new BackgammonEntities())
            {
                avatarBytes = databaseContext.Profiles
                    .AsNoTracking()
                    .Where(profile => profile.IdProfilePK == profileId)
                    .Select(profile => profile.Avatar.AvailableAvatar)
                    .FirstOrDefault();
            }

            if (avatarBytes == null)
            {
                avatarBytes = new byte[0];
            }

            return avatarBytes;
        }
    }
}
