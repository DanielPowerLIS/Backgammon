using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;

namespace Backgammon.Server.Tests.Services
{
    internal sealed class AccountRepositoryStub : IAccountRepository
    {
        public Func<string, List<Account>> FindAccounts { get; set; }
        public Func<string, bool> IsEmailRegistered { get; set; }
        public Func<string, bool> IsUsernameRegistered { get; set; }
        public Action<Account> CreateAccount { get; set; }
        public Func<int, Account> FindById { get; set; }
        public Func<int, Account> FindByProfileId { get; set; }
        public Func<int, string, string, bool> UpdatePassword { get; set; }

        public Task<List<Account>> GetAccountsByIdentifierAsync(string accountIdentifier)
        {
            return Task.FromResult(FindAccounts(accountIdentifier));
        }

        public Task<bool> IsEmailRegisteredAsync(string emailAddress)
        {
            return Task.FromResult(IsEmailRegistered(emailAddress));
        }

        public Task<bool> IsUsernameRegisteredAsync(string playerUsername)
        {
            return Task.FromResult(IsUsernameRegistered(playerUsername));
        }

        public Task CreateAccountAsync(Account playerAccount)
        {
            CreateAccount(playerAccount);
            return Task.CompletedTask;
        }

        public Task<Account> GetAccountByIdAsync(int accountId)
        {
            return Task.FromResult(FindById(accountId));
        }

        public Task<Account> GetAccountByProfileIdAsync(int profileId)
        {
            return Task.FromResult(FindByProfileId(profileId));
        }

        public Task<bool> UpdatePasswordAsync(int accountId, string expectedPasswordHash, string newPasswordHash)
        {
            return Task.FromResult(UpdatePassword(accountId, expectedPasswordHash, newPasswordHash));
        }
    }
}
