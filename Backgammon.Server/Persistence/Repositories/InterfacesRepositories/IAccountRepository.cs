using System.Collections.Generic;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;

namespace Backgammon.Server.Persistence.Repositories.InterfacesRepositories
{
    internal interface IAccountRepository
    {
        Task<List<Account>> GetAccountsByIdentifierAsync(string accountIdentifier);

        Task<bool> IsEmailRegisteredAsync(string emailAddress);

        Task<bool> IsUsernameRegisteredAsync(string playerUsername);

        Task CreateAccountAsync(Account playerAccount);

        Task<Account> GetAccountByIdAsync(int accountId);

        Task<Account> GetAccountByProfileIdAsync(int profileId);

        Task<bool> UpdatePasswordAsync(int accountId, string expectedPasswordHash, string newPasswordHash);
    }
}
