using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Backgammon.Server.Tests.Persistence
{
    internal sealed class InMemorySet<T> : DbSet<T>, IQueryable<T>, IDbAsyncEnumerable<T> where T : class
    {
        private readonly List<T> _items = new List<T>();

        Type IQueryable.ElementType => typeof(T);

        Expression IQueryable.Expression => _items.AsQueryable().Expression;

        IQueryProvider IQueryable.Provider => new AsyncProvider(_items.AsQueryable().Provider);

        public override T Add(T entity)
        {
            _items.Add(entity);
            return entity;
        }

        public override T Remove(T entity)
        {
            _items.Remove(entity);
            return entity;
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

        IDbAsyncEnumerator<T> IDbAsyncEnumerable<T>.GetAsyncEnumerator() => new AsyncEnumerator<T>(_items.GetEnumerator());

        IDbAsyncEnumerator IDbAsyncEnumerable.GetAsyncEnumerator() => new AsyncEnumerator<T>(_items.GetEnumerator());
    }

    internal sealed class AsyncProvider : IDbAsyncQueryProvider
    {
        private readonly IQueryProvider _inner;

        public AsyncProvider(IQueryProvider inner)
        {
            _inner = inner;
        }

        public IQueryable CreateQuery(Expression expression)
        {
            return _inner.CreateQuery(expression);
        }

        public IQueryable<T> CreateQuery<T>(Expression expression)
        {
            return new AsyncQuery<T>(expression);
        }

        public object Execute(Expression expression) => _inner.Execute(expression);

        public T Execute<T>(Expression expression) => _inner.Execute<T>(expression);

        public Task<object> ExecuteAsync(Expression expression, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Execute(expression));
        }

        public Task<T> ExecuteAsync<T>(Expression expression, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Execute<T>(expression));
        }
    }

    internal sealed class AsyncQuery<T> : EnumerableQuery<T>, IQueryable<T>, IDbAsyncEnumerable<T>
    {
        public AsyncQuery(Expression expression) : base(expression)
        {
        }

        IQueryProvider IQueryable.Provider => new AsyncProvider(this);

        public IDbAsyncEnumerator<T> GetAsyncEnumerator()
        {
            return new AsyncEnumerator<T>(((IEnumerable<T>)this).GetEnumerator());
        }

        IDbAsyncEnumerator IDbAsyncEnumerable.GetAsyncEnumerator() => GetAsyncEnumerator();
    }

    internal sealed class AsyncEnumerator<T> : IDbAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;

        public AsyncEnumerator(IEnumerator<T> enumerator)
        {
            _inner = enumerator;
        }

        public T Current => _inner.Current;

        object IDbAsyncEnumerator.Current => Current;

        public Task<bool> MoveNextAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_inner.MoveNext());
        }

        public void Dispose() => _inner.Dispose();
    }
}
