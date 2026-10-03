using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql;
using NpgsqlTypes;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace Atmaca.GroundStation.Flights;

/// <summary>
/// PostgreSQL: binary COPY on the connection of the unit of work, so the rows belong to its transaction.
/// Other providers (the SQLite tests) add the entities to the context as usual.
/// </summary>
[ExposeServices(typeof(ITelemetrySampleWriter))]
public class EfCoreTelemetrySampleWriter : ITelemetrySampleWriter, ITransientDependency
{
    /// <summary>Copy order; must match the writes in <see cref="WriteRowAsync"/>.</summary>
    private static readonly string[] Properties =
    [
        nameof(TelemetrySample.FlightId), nameof(TelemetrySample.Index), nameof(TelemetrySample.Time),
        nameof(TelemetrySample.Armed), nameof(TelemetrySample.Latitude), nameof(TelemetrySample.Longitude),
        nameof(TelemetrySample.Altitude), nameof(TelemetrySample.GroundSpeed), nameof(TelemetrySample.Voltage),
        nameof(TelemetrySample.Current), nameof(TelemetrySample.MahDrawn), nameof(TelemetrySample.FlightMode),
        nameof(TelemetrySample.RthReason), nameof(TelemetrySample.Failsafe), nameof(TelemetrySample.RcLinkOk),
        nameof(TelemetrySample.SticksCentered), nameof(TelemetrySample.GpsSats)
    ];

    private readonly IDbContextProvider<GroundStationDbContext> _dbContextProvider;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public EfCoreTelemetrySampleWriter(
        IDbContextProvider<GroundStationDbContext> dbContextProvider,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _dbContextProvider = dbContextProvider;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task InsertAsync(IReadOnlyCollection<TelemetrySample> samples, CancellationToken cancellationToken = default)
    {
        if (samples.Count == 0)
        {
            return;
        }

        var dbContext = await _dbContextProvider.GetDbContextAsync();
        if (!dbContext.Database.IsNpgsql())
        {
            await dbContext.Set<TelemetrySample>().AddRangeAsync(samples, cancellationToken);
            return;
        }

        // The flight row must exist before COPY checks the foreign key.
        if (_unitOfWorkManager.Current != null)
        {
            await _unitOfWorkManager.Current.SaveChangesAsync(cancellationToken);
        }

        var entityType = dbContext.Model.FindEntityType(typeof(TelemetrySample))!;
        var tableName = entityType.GetTableName()!;
        var schema = entityType.GetSchema();
        var table = StoreObjectIdentifier.Table(tableName, schema);
        var columns = string.Join(", ", Properties.Select(p => Quote(entityType.FindProperty(p)!.GetColumnName(table)!)));
        var target = (schema == null ? string.Empty : Quote(schema) + ".") + Quote(tableName);

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        var opened = connection.State != ConnectionState.Open;
        if (opened)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            await using var importer = await connection.BeginBinaryImportAsync(
                $"COPY {target} ({columns}) FROM STDIN (FORMAT BINARY)", cancellationToken);
            foreach (var sample in samples)
            {
                await WriteRowAsync(importer, sample, cancellationToken);
            }

            await importer.CompleteAsync(cancellationToken);
        }
        finally
        {
            if (opened)
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }
    }

    private static async Task WriteRowAsync(NpgsqlBinaryImporter importer, TelemetrySample s, CancellationToken cancellationToken)
    {
        await importer.StartRowAsync(cancellationToken);
        await importer.WriteAsync(s.FlightId, NpgsqlDbType.Uuid, cancellationToken);
        await importer.WriteAsync(s.Index, NpgsqlDbType.Integer, cancellationToken);
        await importer.WriteAsync(s.Time, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.Armed, NpgsqlDbType.Boolean, cancellationToken);
        await importer.WriteAsync(s.Latitude, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.Longitude, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.Altitude, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.GroundSpeed, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.Voltage, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.Current, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync(s.MahDrawn, NpgsqlDbType.Double, cancellationToken);
        await importer.WriteAsync((int)s.FlightMode, NpgsqlDbType.Integer, cancellationToken);
        await importer.WriteAsync((int)s.RthReason, NpgsqlDbType.Integer, cancellationToken);
        await importer.WriteAsync(s.Failsafe, NpgsqlDbType.Boolean, cancellationToken);
        await importer.WriteAsync(s.RcLinkOk, NpgsqlDbType.Boolean, cancellationToken);
        await importer.WriteAsync(s.SticksCentered, NpgsqlDbType.Boolean, cancellationToken);
        await importer.WriteAsync(s.GpsSats, NpgsqlDbType.Integer, cancellationToken);
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
