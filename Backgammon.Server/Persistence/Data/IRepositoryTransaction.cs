using System;

namespace Backgammon.Server.Persistence.Data
{
    internal interface IRepositoryTransaction : IDisposable
    {
        void Commit();
    }
}
