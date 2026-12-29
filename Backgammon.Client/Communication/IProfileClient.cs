using System.Threading.Tasks;

using Backgammon.Client.ProfileReference;

namespace Backgammon.Client.Communication
{
    internal interface IProfileClient
    {
        Task<PlayerProfile> GetPlayerProfileAsync(string sessionId);

        Task<PlayerProfile> GetFriendProfileAsync(string sessionId, int friendAccountId);

        Task<Avatar[]> GetAvailableAvatarsAsync(string sessionId);

        Task ChangeAvatarAsync(string sessionId, int idAvatar);

        Task UpdateDescriptionAsync(string sessionId, string description);
    }
}
