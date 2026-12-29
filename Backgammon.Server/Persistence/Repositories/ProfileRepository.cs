using System.Collections.Generic;
using System;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;

namespace Backgammon.Server.Persistence.Repositories
{
    internal class ProfileRepository : IProfileRepository
    {
        private readonly Func<IBackgammonDataContext> _openContext;

        public ProfileRepository()
            : this(() => new BackgammonEntities())
        {
        }

        internal ProfileRepository(Func<IBackgammonDataContext> openContext)
        {
            _openContext = openContext;
        }

        public async Task<List<Profile>> GetAllProfilesAsync()
        {
            using (IBackgammonDataContext databaseContext = _openContext())
            {
                List<Profile> allProfiles = await databaseContext.Profiles.AsNoTracking().ToListAsync()
                    .ConfigureAwait(false);

                return allProfiles;
            }
        }

        public async Task<Profile> GetFullProfileAsync(int profileId)
        {
            using (IBackgammonDataContext databaseContext = _openContext())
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
            using (IBackgammonDataContext databaseContext = _openContext())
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
            using (IBackgammonDataContext databaseContext = _openContext())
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
            using (IBackgammonDataContext databaseContext = _openContext())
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

            using (IBackgammonDataContext databaseContext = _openContext())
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
