using System.Data;
using System.Data.Entity;

namespace Backgammon.Server.Persistence.Data
{
    public partial class BackgammonEntities : IBackgammonDataContext
    {
        IRepositoryTransaction IBackgammonDataContext.BeginTransaction(IsolationLevel isolationLevel)
        {
            DbContextTransaction transaction = isolationLevel == IsolationLevel.Unspecified
                ? Database.BeginTransaction()
                : Database.BeginTransaction(isolationLevel);
            return new RepositoryTransaction(transaction);
        }

        private sealed class RepositoryTransaction : IRepositoryTransaction
        {
            private readonly DbContextTransaction _transaction;

            public RepositoryTransaction(DbContextTransaction transaction)
            {
                _transaction = transaction;
            }

            public void Commit()
            {
                _transaction.Commit();
            }

            public void Dispose()
            {
                _transaction.Dispose();
            }
        }
    }
}
