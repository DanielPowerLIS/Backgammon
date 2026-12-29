using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class ProfileRepositoryStub : IProfileRepository
    {
        public Func<int, Profile> ReadProfile { get; set; }
        public Func<List<Avatar>> ReadAvatars { get; set; }
        public Action<int, int> SetAvatar { get; set; }
        public Action<int, string> SetDescription { get; set; }

        public Task<List<Profile>> GetAllProfilesAsync()
        {
            throw new NotSupportedException();
        }

        public Task<Profile> GetFullProfileAsync(int profileId)
        {
            return Task.FromResult(ReadProfile(profileId));
        }

        public Task<List<Avatar>> GetAvatarsAsync()
        {
            return Task.FromResult(ReadAvatars());
        }

        public Task ChangeAvatarAsync(int profileId, int avatarId)
        {
            SetAvatar(profileId, avatarId);
            return Task.CompletedTask;
        }

        public Task UpdateDescriptionAsync(int profileId, string description)
        {
            SetDescription(profileId, description);
            return Task.CompletedTask;
        }

        public byte[] GetAvatarBytes(int profileId)
        {
            throw new NotSupportedException();
        }
    }
}
