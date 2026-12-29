using System;
using System.Data;
using System.Data.Entity;
using System.Threading.Tasks;

using Backgammon.Server.Persistence.Data;

namespace Backgammon.Server.Tests.Persistence
{
    internal sealed class InMemoryDataContext : IBackgammonDataContext
    {
        public DbSet<Account> Accounts { get; } = new InMemorySet<Account>();
        public DbSet<Avatar> Avatars { get; } = new InMemorySet<Avatar>();
        public DbSet<FriendRequest> FriendRequests { get; } = new InMemorySet<FriendRequest>();
        public DbSet<FriendShip> FriendShips { get; } = new InMemorySet<FriendShip>();
        public DbSet<Match> Matches { get; } = new InMemorySet<Match>();
        public DbSet<Profile> Profiles { get; } = new InMemorySet<Profile>();
        public int Saves { get; private set; }
        public int Commits { get; private set; }
        public int TransactionDisposals { get; private set; }
        public int Disposals { get; private set; }
        public IsolationLevel? TransactionIsolation { get; private set; }
        public Exception SaveError { get; set; }

        public int SaveChanges()
        {
            Saves++;
            if (SaveError != null)
            {
                throw SaveError;
            }
            return 1;
        }

        public Task<int> SaveChangesAsync()
        {
            return Task.FromResult(SaveChanges());
        }

        public IRepositoryTransaction BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified)
        {
            TransactionIsolation = isolationLevel;
            return new RecordedTransaction(this);
        }

        public void Dispose()
        {
            Disposals++;
        }

        private sealed class RecordedTransaction : IRepositoryTransaction
        {
            private readonly InMemoryDataContext _context;

            public RecordedTransaction(InMemoryDataContext context)
            {
                _context = context;
            }

            public void Commit()
            {
                _context.Commits++;
            }

            public void Dispose()
            {
                _context.TransactionDisposals++;
            }
        }
    }
}
