using System.Security.Cryptography;
using System.Text;
using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NetTopologySuite.Geometries;

namespace JajaRent.Infrastructure;

public sealed class EfStore(AppDbContext db) : IStore, ISearchIndex
{
    public IQueryable<T> Query<T>()
        where T : class => db.Set<T>();

    public Task<List<T>> List<T>(IQueryable<T> query, CancellationToken ct) =>
        query.ToListAsync(ct);

    public Task<T?> First<T>(IQueryable<T> query, CancellationToken ct) =>
        query.FirstOrDefaultAsync(ct);

    public Task<int> Count<T>(IQueryable<T> query, CancellationToken ct) => query.CountAsync(ct);

    public void Add<T>(T entity)
        where T : class => db.Add(entity);

    public void Remove<T>(T entity)
        where T : class => db.Remove(entity);

    public async Task Save(CancellationToken ct) => await db.SaveChangesAsync(ct);

    public async Task<ITransaction> Begin(string resource, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        var key = BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes(resource)), 0);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({key})", ct);
        return new Transaction(transaction);
    }

    private sealed class Transaction(IDbContextTransaction transaction) : ITransaction
    {
        public Task Commit(CancellationToken ct) => transaction.CommitAsync(ct);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    public IQueryable<Property> ApplySpatial(IQueryable<Property> q, SearchRequest r)
    {
        // Search the same disclosed/approximate point returned by the API to prevent radius triangulation.
        if (r.Latitude.HasValue && r.Longitude.HasValue && r.RadiusKm.HasValue)
        {
            var point = new Point(r.Longitude.Value, r.Latitude.Value) { SRID = 4326 };
            var metres = r.RadiusKm.Value * 1000;
            q = q.Where(p =>
                EF.Functions.IsWithinDistance(
                    EF.Property<Point>(p.Location, "PublicPoint"),
                    point,
                    metres,
                    true
                )
            );
        }
        if (r.South.HasValue && r.North.HasValue && r.West.HasValue && r.East.HasValue)
            q = q.Where(p =>
                EF.Property<double?>(p.Location, "PublicLatitude") >= r.South
                && EF.Property<double?>(p.Location, "PublicLatitude") <= r.North
                && EF.Property<double?>(p.Location, "PublicLongitude") >= r.West
                && EF.Property<double?>(p.Location, "PublicLongitude") <= r.East
            );
        return q;
    }
}
