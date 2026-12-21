// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#pragma warning disable EF1001
#pragma warning disable CS1591

using Microsoft.EntityFrameworkCore.Update.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Update.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class NpgsqlBulkImporter(
    IRelationalConnection connection,
    IRelationalCommandBuilderFactory commandBuilderFactory,
    ISqlGenerationHelper sqlGenerationHelper,
    IRelationalCommandDiagnosticsLogger logger,
    ICurrentDbContext currentDbContext)
    : RelationalBulkImporter(connection, commandBuilderFactory, sqlGenerationHelper, logger, currentDbContext)
{
    protected override bool CanExecuteNativeImport(IEntityType entityType, BulkImportOptions? options)
    {
        if (Connection.DbConnection is not NpgsqlConnection
            || GetEffectiveTimeout(options).HasValue)
        {
            return false;
        }

        var (_, storeObject) = GetTableAndStoreObject(entityType, options);
        var keepIdentity = options?.KeepIdentity ?? false;

        return entityType.GetFlattenedProperties().Any(
            property => IsWritableProperty(property, storeObject, keepIdentity));
    }

    protected override void ExecuteNativeImport<TEntity>(
        IEntityType entityType,
        IEnumerable<TEntity> entities,
        BulkImportOptions? options)
    {
        var (destinationTable, storeObject) = GetTableAndStoreObject(entityType, options);
        using var reader = CreateReader(entityType, entities, storeObject, options);
        var columnList = GetColumnList(reader);
        var columnParameters = GetColumnParameters(reader);
        var commandText = $"COPY {destinationTable} ({columnList}) FROM STDIN (FORMAT BINARY)";
        var connection = (NpgsqlConnection)Connection.DbConnection;

        Connection.Open();
        try
        {
            using var importer = connection.BeginBinaryImport(commandText);
            while (reader.Read())
            {
                WriteRow(importer, reader, columnParameters);
            }

            importer.Complete();
        }
        finally
        {
            Connection.Close();
        }
    }

    protected override Task ExecuteNativeImportAsync<TEntity>(
        IEntityType entityType,
        IEnumerable<TEntity> entities,
        BulkImportOptions? options,
        CancellationToken cancellationToken)
    {
        var (destinationTable, storeObject) = GetTableAndStoreObject(entityType, options);
        var reader = CreateReader(entityType, entities, storeObject, options);

        return ExecuteNativeImportAsync(reader, destinationTable, cancellationToken);
    }

    protected override Task ExecuteNativeImportAsync<TEntity>(
        IEntityType entityType,
        IAsyncEnumerable<TEntity> entities,
        BulkImportOptions? options,
        CancellationToken cancellationToken)
    {
        var (destinationTable, storeObject) = GetTableAndStoreObject(entityType, options);
        var reader = CreateReader(entityType, entities, storeObject, options, cancellationToken);

        return ExecuteNativeImportAsync(reader, destinationTable, cancellationToken);
    }

    private EntityDataReader<TEntity> CreateReader<TEntity>(
        IEntityType entityType,
        IEnumerable<TEntity> entities,
        StoreObjectIdentifier storeObject,
        BulkImportOptions? options)
        where TEntity : class
    {
        var keepIdentity = options?.KeepIdentity ?? false;
        return new EntityDataReader<TEntity>(
            entityType,
            entities,
            storeObject,
            keepIdentity,
            property => IsStoreGeneratedKey(property, storeObject));
    }

    private EntityDataReader<TEntity> CreateReader<TEntity>(
        IEntityType entityType,
        IAsyncEnumerable<TEntity> entities,
        StoreObjectIdentifier storeObject,
        BulkImportOptions? options,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var keepIdentity = options?.KeepIdentity ?? false;
        return new EntityDataReader<TEntity>(
            entityType,
            entities,
            storeObject,
            keepIdentity,
            property => IsStoreGeneratedKey(property, storeObject),
            cancellationToken);
    }

    private async Task ExecuteNativeImportAsync<TEntity>(
        EntityDataReader<TEntity> reader,
        string destinationTable,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        await using (reader.ConfigureAwait(false))
        {
            var columnList = GetColumnList(reader);
            var columnParameters = GetColumnParameters(reader);
            var commandText = $"COPY {destinationTable} ({columnList}) FROM STDIN (FORMAT BINARY)";
            var connection = (NpgsqlConnection)Connection.DbConnection;

            await Connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var importer = await connection.BeginBinaryImportAsync(commandText, cancellationToken).ConfigureAwait(false);
                await using (importer.ConfigureAwait(false))
                {
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        await WriteRowAsync(importer, reader, columnParameters, cancellationToken).ConfigureAwait(false);
                    }

                    await importer.CompleteAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                await Connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    private string GetColumnList<TEntity>(EntityDataReader<TEntity> reader)
        where TEntity : class
        => string.Join(
            ", ",
            reader.ColumnNames.Select(SqlGenerationHelper.DelimitIdentifier));

    private static NpgsqlParameter[] GetColumnParameters<TEntity>(EntityDataReader<TEntity> reader)
        where TEntity : class
    {
        var parameters = new NpgsqlParameter[reader.ColumnMappings.Count];
        using var command = new NpgsqlCommand();
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i] = (NpgsqlParameter)reader.ColumnMappings[i].TypeMapping.CreateParameter(command, $"p{i}", null);
        }

        return parameters;
    }

    private static bool IsWritableProperty(
        IProperty property,
        StoreObjectIdentifier storeObject,
        bool keepIdentity)
    {
        if (property.GetColumnName(storeObject) is null
            || property.GetComputedColumnSql() is not null
            || property.GetBeforeSaveBehavior() == PropertySaveBehavior.Ignore
            || property.ValueGenerated == ValueGenerated.OnAddOrUpdate)
        {
            return false;
        }

        return keepIdentity || !IsStoreGeneratedKey(property, storeObject);
    }

    private static bool IsStoreGeneratedKey(IProperty property, StoreObjectIdentifier storeObject)
        => property.GetValueGenerationStrategy(storeObject).IsIdentity()
            || (property.IsPrimaryKey()
                && property.ValueGenerated == ValueGenerated.OnAdd
                && property.ClrType != typeof(Guid)
                && property.GetValueGeneratorFactory() is null);

    private static void WriteRow<TEntity>(
        NpgsqlBinaryImporter importer,
        EntityDataReader<TEntity> reader,
        IReadOnlyList<NpgsqlParameter> columnParameters)
        where TEntity : class
    {
        importer.StartRow();
        for (var i = 0; i < columnParameters.Count; i++)
        {
            var value = reader.GetValue(i);
            if (value is DBNull)
            {
                importer.WriteNull();
                continue;
            }

            var parameter = columnParameters[i];
            if (parameter.DataTypeName is { } dataTypeName)
            {
                importer.Write(value, dataTypeName);
            }
            else if (parameter.NpgsqlDbType != NpgsqlTypes.NpgsqlDbType.Unknown)
            {
                importer.Write(value, parameter.NpgsqlDbType);
            }
            else
            {
                importer.Write(value);
            }
        }
    }

    private static async Task WriteRowAsync<TEntity>(
        NpgsqlBinaryImporter importer,
        EntityDataReader<TEntity> reader,
        IReadOnlyList<NpgsqlParameter> columnParameters,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        await importer.StartRowAsync(cancellationToken).ConfigureAwait(false);
        for (var i = 0; i < columnParameters.Count; i++)
        {
            var value = reader.GetValue(i);
            if (value is DBNull)
            {
                await importer.WriteNullAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            var parameter = columnParameters[i];
            if (parameter.DataTypeName is { } dataTypeName)
            {
                await importer.WriteAsync(value, dataTypeName, cancellationToken).ConfigureAwait(false);
            }
            else if (parameter.NpgsqlDbType != NpgsqlTypes.NpgsqlDbType.Unknown)
            {
                await importer.WriteAsync(value, parameter.NpgsqlDbType, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await importer.WriteAsync(value, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
