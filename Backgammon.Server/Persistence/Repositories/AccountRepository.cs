using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Entity;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories.InterfacesRepositories;
using Backgammon.Server.SupportServices;
using Backgammon.Server.SupportServices.Exceptions;

namespace Backgammon.Server.Persistence.Repositories
{
    internal class AccountRepository : IAccountRepository
    {
        private static readonly int MaximumCodeAttempts = 10;

        private static readonly int CodeLength = 8;

        public async Task<List<Account>> GetAccountsByIdentifierAsync(string accountIdentifier)
        {
            bool isEmailIdentifier = accountIdentifier.Contains("@");

            using (var databaseContext = new BackgammonEntities())
            {
                IQueryable<Account> accountsQuery = databaseContext.Accounts.AsNoTracking()
                    .Include(playerAccount => playerAccount.Profile);

                if (isEmailIdentifier)
                {
                    accountsQuery = accountsQuery.Where(
                        playerAccount => playerAccount.Email == accountIdentifier);
                }
                else
                {
                    accountsQuery = accountsQuery.Where(
                        playerAccount => playerAccount.Profile.Username == accountIdentifier);
                }

                List<Account> matchingAccounts = await accountsQuery
                    .ToListAsync()
                    .ConfigureAwait(false);

                return matchingAccounts;
            }
        }
        public async Task<bool> IsEmailRegisteredAsync(string emailAddress)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                bool emailRegistered = await databaseContext.Accounts
                    .AnyAsync(playerAccount => playerAccount.Email == emailAddress)
                    .ConfigureAwait(false);

                return emailRegistered;
            }
        }

        public async Task<bool> IsUsernameRegisteredAsync(string playerUsername)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                bool usernameRegistered = await databaseContext.Profiles
                    .AnyAsync(playerProfile => playerProfile.Username == playerUsername)
                    .ConfigureAwait(false);

                return usernameRegistered;
            }
        }

        public async Task CreateAccountAsync(Account playerAccount)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                playerAccount.AccountCode = await GenerateAvailableCodeAsync(databaseContext).ConfigureAwait(false);

                databaseContext.Accounts.Add(playerAccount);

                await databaseContext.SaveChangesAsync()
                    .ConfigureAwait(false);
            }
        }

        public async Task<Account> GetAccountByIdAsync(int accountId)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                Account account = await databaseContext.Accounts.AsNoTracking()
                    .Include(playerAccount => playerAccount.Profile)
                    .SingleOrDefaultAsync(playerAccount => playerAccount.IdAccountPK == accountId)
                    .ConfigureAwait(false);

                if (account == null)
                {
                    throw new KeyNotFoundException("The requested account was not found.");
                }

                return account;
            }
        }

        public async Task<Account> GetAccountByProfileIdAsync(int profileId)
        {
            using (var databaseContext = new BackgammonEntities())
            {
                Account playerAccount = await databaseContext.Accounts.AsNoTracking()
                    .Include(storedAccount => storedAccount.Profile)
                    .SingleOrDefaultAsync(storedAccount => storedAccount.IdProfileFK == profileId)
                    .ConfigureAwait(false);

                if (playerAccount == null)
                {
                    throw new KeyNotFoundException("The requested account was not found.");
                }

                return playerAccount;
            }
        }

        public async Task<bool> UpdatePasswordAsync(
            int accountId, string expectedPasswordHash, string newPasswordHash)
        {
            ValidatePasswordHashes(expectedPasswordHash, newPasswordHash);

            using (var databaseContext = new BackgammonEntities())
            using (var transaction = databaseContext.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                Account playerAccount = await FindAccountForPasswordUpdateAsync(databaseContext, accountId)
                    .ConfigureAwait(false);
                bool passwordMatches = string.Equals(playerAccount.Password, expectedPasswordHash,
                    StringComparison.Ordinal);

                if (!passwordMatches)
                {
                    return false;
                }

                playerAccount.Password = newPasswordHash;
                playerAccount.LastModified = DateTime.UtcNow;
                await databaseContext.SaveChangesAsync().ConfigureAwait(false);
                transaction.Commit();
                return true;
            }
        }

        private async Task<string> GenerateAvailableCodeAsync(
            BackgammonEntities databaseContext)
        {
            var codeGenerator = new CodeGenerator();

            for (int codeAttempt = 0; codeAttempt < MaximumCodeAttempts; codeAttempt++)
            {
                string accountCode = codeGenerator.Generate(CodeLength);

                bool codeRegistered = await databaseContext.Accounts
                    .AnyAsync(playerAccount => playerAccount.AccountCode == accountCode)
                    .ConfigureAwait(false);

                if (!codeRegistered)
                {
                    return accountCode;
                }
            }

            throw new AccountCodeUnavailableException("Could not generate an available account code.");
        }

        private void ValidatePasswordHashes(string expectedPasswordHash, string newPasswordHash)
        {
            if (string.IsNullOrWhiteSpace(expectedPasswordHash))
            {
                throw new ArgumentException(
                    "The current password hash is required.", nameof(expectedPasswordHash));
            }

            if (string.IsNullOrWhiteSpace(newPasswordHash))
            {
                throw new ArgumentException(
                    "The new password hash is required.", nameof(newPasswordHash));
            }
        }

        private async Task<Account> FindAccountForPasswordUpdateAsync(
            BackgammonEntities databaseContext, int accountId)
        {
            Account playerAccount = await databaseContext.Accounts
                .SingleOrDefaultAsync(storedAccount => storedAccount.IdAccountPK == accountId)
                .ConfigureAwait(false);

            if (playerAccount == null)
            {
                throw new KeyNotFoundException("The requested account was not found.");
            }

            return playerAccount;
        }
    }
}
