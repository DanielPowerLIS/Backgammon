using System.Threading.Tasks;

using Backgammon.Client.Communication;
using Backgammon.Client.ProfileReference;

namespace Backgammon.Client.Controllers.Profile
{
    internal class ProfileController
    {
        private readonly IProfileClient _profileClient;

        public ProfileController()
            : this(new ProfileClient())
        {
        }

        internal ProfileController(IProfileClient profileClient)
        {
            _profileClient = profileClient;
        }

        public async Task<PlayerProfile> GetPlayerProfileAsync(string sessionId)
        {
            PlayerProfile playerProfile = await _profileClient.GetPlayerProfileAsync(sessionId);

            return playerProfile;
        }

        public async Task<PlayerProfile> GetFriendProfileAsync(string sessionId, int friendAccountId)
        {
            PlayerProfile playerProfile =
                await _profileClient.GetFriendProfileAsync(sessionId, friendAccountId);

            return playerProfile;
        }

        public async Task<Avatar[]> GetAvailableAvatarsAsync(string sessionId)
        {
            Avatar[] avatars = await _profileClient.GetAvailableAvatarsAsync(sessionId);

            return avatars;
        }

        public async Task<bool> ChangeAvatarAsync(string sessionId, int idAvatar)
        {
            await _profileClient.ChangeAvatarAsync(sessionId, idAvatar);

            bool changeCompleted = true;

            return changeCompleted;
        }

        public async Task<bool> UpdateDescriptionAsync(string sessionId, string description)
        {
            await _profileClient.UpdateDescriptionAsync(sessionId, description);

            bool updateCompleted = true;

            return updateCompleted;
        }

    }
}
