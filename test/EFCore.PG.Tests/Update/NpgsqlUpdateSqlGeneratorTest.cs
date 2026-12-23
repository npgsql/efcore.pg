using System.Text;
using Microsoft.EntityFrameworkCore.Update.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal.Mapping;
using Npgsql.EntityFrameworkCore.PostgreSQL.TestUtilities;
using Npgsql.EntityFrameworkCore.PostgreSQL.Update.Internal;

// ReSharper disable once CheckNamespace
namespace Npgsql.EntityFrameworkCore.PostgreSQL.Tests.Update;

public class NpgsqlUpdateSqlGeneratorTest
{
    [Theory]
    [InlineData("Name1", "'{0,Name1}'")]
    [InlineData("Nullable", "'{0,Nullable}'")]
    [InlineData("a,b", "ARRAY['0','a,b']::text[]")]
    [InlineData(" a", "ARRAY['0',' a']::text[]")]
    [InlineData(@"a\b", @"ARRAY['0','a\b']::text[]")]
    [InlineData("a}b", "ARRAY['0','a}b']::text[]")]
    [InlineData("a\"b", "ARRAY['0','a\"b']::text[]")]
    [InlineData("a'b", "ARRAY['0','a''b']::text[]")]
    [InlineData("NULL", "ARRAY['0','NULL']::text[]")]
    [InlineData("null", "ARRAY['0','null']::text[]")]
    public void Json_partial_update_path(string propertyName, string expectedPath)
    {
        var sqlGenerationHelper = new NpgsqlSqlGenerationHelper(new RelationalSqlGenerationHelperDependencies());
        var typeMappingSource = new NpgsqlTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>(),
            sqlGenerationHelper,
            new NpgsqlSingletonOptions());
        var sqlGenerator = new NpgsqlUpdateSqlGenerator(new UpdateSqlGeneratorDependencies(sqlGenerationHelper, typeMappingSource));

        var command = new ModificationCommandFactory().CreateNonTrackedModificationCommand(
            new NonTrackedModificationCommandParameters("Blogs", schemaName: null, sensitiveLoggingEnabled: false));
        command.EntityState = EntityState.Modified;
        command.AddColumnModification(
            new ColumnModificationParameters(
                "Posts", value: "1", property: null, columnType: "jsonb", new NpgsqlStructuralJsonTypeMapping("jsonb"),
                new StructuredJsonPath([StructuredJsonPathSegment.Array, new(propertyName)], [0]),
                read: false, write: true, key: false, condition: false, sensitiveLoggingEnabled: false));

        var builder = new StringBuilder();
        sqlGenerator.AppendUpdateOperation(builder, command, commandPosition: 0, out _);

        Assert.StartsWith($"""UPDATE "Blogs" SET "Posts" = jsonb_set("Posts", {expectedPath}, """, builder.ToString());
    }
}
