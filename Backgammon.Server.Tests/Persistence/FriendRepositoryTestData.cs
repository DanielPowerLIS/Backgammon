using System.Linq;

using Backgammon.Server.Persistence.Data;

namespace Backgammon.Server.Tests.Persistence
{
    internal static class FriendRepositoryTestData
    {
        public static InMemoryDataContext CreateContext()
        {
            var context = new InMemoryDataContext();
            context.Accounts.Add(new Account
            {
                IdAccountPK = 11,
                IdProfileFK = 101,
                Email = "ana@example.test",
                AccountCode = "ANACODE1"
            });
            context.Accounts.Add(new Account
            {
                IdAccountPK = 22,
                IdProfileFK = 102,
                Email = "leo@example.test",
                AccountCode = "LEOCODE1"
            });
            context.Accounts.Add(new Account { IdAccountPK = 33, IdProfileFK = 103 });
            return context;
        }

        public static void AddFriendship(InMemoryDataContext context)
        {
            context.FriendShips.Add(new FriendShip { AccountOneId = 11, AccountTwoId = 22 });
        }

        public static void AddRequest(InMemoryDataContext context, int id, int from, int to)
        {
            context.FriendRequests.Add(new FriendRequest
            {
                IdFriendRequestPK = id,
                IssuingAccountFK = from,
                ReceivingAccountFK = to,
                Account = context.Accounts.Single(account => account.IdAccountPK == from),
                Account1 = context.Accounts.Single(account => account.IdAccountPK == to)
            });
        }
    }
}
