using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal.Mapping;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.Storage;

internal static class RelationalTypeMappingExtensions
{
    internal static string GenerateEmbeddedSqlLiteral(this RelationalTypeMapping mapping, object? value)
        => mapping switch
        {
            NpgsqlTypeMapping npgsqlMapping => npgsqlMapping.GenerateEmbeddedSqlLiteral(value),
            // Range bounds use the float's text representation without the SQL type name.
            NpgsqlFloatTypeMapping { Converter: { } converter }
                => FloatTypeMapping.Default.Clone(converter: converter).GenerateSqlLiteral(value),
            NpgsqlFloatTypeMapping => FloatTypeMapping.Default.GenerateSqlLiteral(value),
            _ => mapping.GenerateSqlLiteral(value)
        };
}
