using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;
using Backgammon.Server.Persistence.Repositories;
using Backgammon.Server.SupportServices.Exceptions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Backgammon.Server.Tests.Persistence
{
    [TestClass]
    public sealed class AccountRepositoryTests
    {
        [TestMethod]
        [TestCategory("Normal")]
        [DataRow("ana@example.test")]
        [DataRow("ana")]
        public async Task GetAccountsByIdentifierAsync_ReturnsOnlyMatchingAccounts(string identifier)
        {
            var context = CreateContext();
            context.Accounts.Add(new Account { IdAccountPK = 13, Email = "ana@example.test", Profile = context.Profiles.First() });
            var repository = CreateRepository(context);

            var accounts = await repository.GetAccountsByIdentifierAsync(identifier);

            Assert.AreSequenceEqual(new[] { 11, 13 }, accounts.Select(account => account.IdAccountPK));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow("other@example.test")]
        [DataRow("other")]
        public async Task GetAccountsByIdentifierAsync_UnknownIdentifier_ReturnsEmpty(string identifier)
        {
            var repository = CreateRepository(CreateContext());

            var accounts = await repository.GetAccountsByIdentifierAsync(identifier);

            Assert.IsEmpty(accounts);
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task IsEmailRegisteredAsync_KnownEmail_ReturnsTrue()
        {
            var repository = CreateRepository(CreateContext());

            Assert.IsTrue(await repository.IsEmailRegisteredAsync("ana@example.test"));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task IsEmailRegisteredAsync_UnknownEmail_ReturnsFalse()
        {
            var repository = CreateRepository(CreateContext());

            Assert.IsFalse(await repository.IsEmailRegisteredAsync("other@example.test"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task IsUsernameRegisteredAsync_KnownUsername_ReturnsTrue()
        {
            var repository = CreateRepository(CreateContext());

            Assert.IsTrue(await repository.IsUsernameRegisteredAsync("ana"));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        public async Task IsUsernameRegisteredAsync_UnknownUsername_ReturnsFalse()
        {
            var repository = CreateRepository(CreateContext());

            Assert.IsFalse(await repository.IsUsernameRegisteredAsync("other"));
        }

        [TestMethod]
        [TestCategory("Normal")]
        [DataRow(true)]
        [DataRow(false)]
        public async Task GetAccountAsync_FindsAccountWithItsProfile(bool byProfile)
        {
            var repository = CreateRepository(CreateContext());

            Account result = byProfile
                ? await repository.GetAccountByProfileIdAsync(101)
                : await repository.GetAccountByIdAsync(11);

            Assert.AreEqual((11, "ana"), (result.IdAccountPK, result.Profile.Username));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetAccountByIdAsync_MissingAccount_Throws()
        {
            var repository = CreateRepository(CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => repository.GetAccountByIdAsync(99));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetAccountByProfileIdAsync_MissingProfile_Throws()
        {
            var repository = CreateRepository(CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => repository.GetAccountByProfileIdAsync(99));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task GetAccountByProfileIdAsync_MultipleAccounts_Throws()
        {
            var context = CreateContext();
            context.Accounts.Add(new Account { IdAccountPK = 13, IdProfileFK = 101 });
            var repository = CreateRepository(context);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => repository.GetAccountByProfileIdAsync(101));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task CreateAccountAsync_AvailableCode_PersistsNewAccount()
        {
            var context = CreateContext();
            var repository = CreateRepository(context);
            var account = new Account { IdAccountPK = 13 };

            await repository.CreateAccountAsync(account);

            Assert.AreEqual(("NEWCODE1", 1), (context.Accounts.Single(item => item.IdAccountPK == 13).AccountCode, context.Saves));
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow(1)]
        [DataRow(9)]
        public async Task CreateAccountAsync_CodeCollisions_UsesAvailableCode(int collisions)
        {
            var context = CreateContext();
            int attempts = 0;
            string GenerateCode(int length)
            {
                attempts++;
                return attempts <= collisions ? "ANACODE1" : new string('X', length);
            }
            var repository = new AccountRepository(() => context, GenerateCode);
            var account = new Account { IdAccountPK = 13 };

            await repository.CreateAccountAsync(account);

            Assert.AreEqual(("XXXXXXXX", collisions + 1), (account.AccountCode, attempts));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task CreateAccountAsync_AllCandidatesUsed_DoesNotWrite()
        {
            var context = CreateContext();
            int attempts = 0;
            string GenerateExistingCode(int length)
            {
                attempts++;
                return "ANACODE1";
            }
            var repository = new AccountRepository(() => context, GenerateExistingCode);

            try
            {
                await repository.CreateAccountAsync(new Account { IdAccountPK = 13 });
            }
            catch (AccountCodeUnavailableException)
            {
            }

            Assert.AreEqual((10, 0, 1), (attempts, context.Saves, context.Disposals));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task CreateAccountAsync_AllCandidatesUsed_ThrowsAccountCodeUnavailable()
        {
            var context = CreateContext();
            var repository = new AccountRepository(() => context, length => "ANACODE1");

            await Assert.ThrowsExactlyAsync<AccountCodeUnavailableException>(
                () => repository.CreateAccountAsync(new Account { IdAccountPK = 13 }));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task CreateAccountAsync_SaveFails_PropagatesStorageError()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Account write failed.");
            var repository = CreateRepository(context);

            await Assert.ThrowsExactlyAsync<DataException>(
                () => repository.CreateAccountAsync(new Account { IdAccountPK = 13 }));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UpdatePasswordAsync_MatchingValue_UpdatesAndCommits()
        {
            var context = CreateContext();
            var repository = CreateRepository(context);

            bool updated = await repository.UpdatePasswordAsync(11, "stored-value", "replacement");

            Assert.AreEqual(
                (true, "replacement", 1, 1, (IsolationLevel?)IsolationLevel.Serializable),
                (updated, context.Accounts.First().Password, context.Saves, context.Commits, context.TransactionIsolation));
        }

        [TestMethod]
        [TestCategory("Normal")]
        public async Task UpdatePasswordAsync_MatchingValue_UpdatesLastModified()
        {
            var context = CreateContext();
            var repository = CreateRepository(context);
            DateTime previousModification = context.Accounts.First().LastModified.Value;

            await repository.UpdatePasswordAsync(11, "stored-value", "replacement");

            Assert.IsGreaterThan(previousModification, context.Accounts.First().LastModified.GetValueOrDefault());
        }

        [TestMethod]
        [TestCategory("Alternate")]
        [DataRow("different-value")]
        [DataRow("STORED-VALUE")]
        public async Task UpdatePasswordAsync_DifferentValue_DoesNotWrite(string expected)
        {
            var context = CreateContext();
            var repository = CreateRepository(context);

            bool updated = await repository.UpdatePasswordAsync(11, expected, "replacement");

            Assert.AreEqual((false, "stored-value", 0, 0),
                (updated, context.Accounts.First().Password, context.Saves, context.Commits));
        }

        [TestMethod]
        [TestCategory("Exception")]
        [DataRow(null, "replacement")]
        [DataRow("stored-value", " ")]
        public async Task UpdatePasswordAsync_InvalidValue_Throws(string expected, string replacement)
        {
            var repository = CreateRepository(CreateContext());

            await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => repository.UpdatePasswordAsync(11, expected, replacement));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task UpdatePasswordAsync_MissingAccount_Throws()
        {
            var repository = CreateRepository(CreateContext());

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => repository.UpdatePasswordAsync(99, "stored-value", "replacement"));
        }

        [TestMethod]
        [TestCategory("Exception")]
        public async Task UpdatePasswordAsync_SaveFails_DisposesWithoutCommitting()
        {
            var context = CreateContext();
            context.SaveError = new DataException("Password write failed.");
            var repository = CreateRepository(context);

            try
            {
                await repository.UpdatePasswordAsync(11, "stored-value", "replacement");
            }
            catch (DataException)
            {
            }

            Assert.AreEqual((1, 0, 1, 1),
                (context.Saves, context.Commits, context.TransactionDisposals, context.Disposals));
        }

        private static InMemoryDataContext CreateContext()
        {
            var context = new InMemoryDataContext();
            var firstProfile = new Profile { IdProfilePK = 101, Username = "ana" };
            var secondProfile = new Profile { IdProfilePK = 102, Username = "leo" };
            context.Profiles.Add(firstProfile);
            context.Profiles.Add(secondProfile);
            context.Accounts.Add(new Account
            {
                IdAccountPK = 11,
                IdProfileFK = 101,
                Profile = firstProfile,
                Email = "ana@example.test",
                AccountCode = "ANACODE1",
                Password = "stored-value",
                LastModified = new DateTime(2020, 1, 1)
            });
            context.Accounts.Add(new Account
            {
                IdAccountPK = 12,
                IdProfileFK = 102,
                Profile = secondProfile,
                Email = "leo@example.test",
                AccountCode = "LEOCODE1"
            });
            return context;
        }

        private static AccountRepository CreateRepository(InMemoryDataContext context)
        {
            return new AccountRepository(() => context, length => "NEWCODE1");
        }
    }
}
