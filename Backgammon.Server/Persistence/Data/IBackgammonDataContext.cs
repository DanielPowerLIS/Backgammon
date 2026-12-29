using System;
using System.Data;
using System.Data.Entity;
using System.Threading.Tasks;

namespace Backgammon.Server.Persistence.Data
{
    internal interface IBackgammonDataContext : IDisposable
    {
        DbSet<Account> Accounts { get; }

        DbSet<Avatar> Avatars { get; }

        DbSet<FriendRequest> FriendRequests { get; }

        DbSet<FriendShip> FriendShips { get; }

        DbSet<Match> Matches { get; }

        DbSet<Profile> Profiles { get; }

        int SaveChanges();

        Task<int> SaveChangesAsync();

        IRepositoryTransaction BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified);
    }
}
