using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Npgsql specific extension methods for the builders of migration operations.
/// </summary>
public static class NpgsqlOperationBuilderExtensions
{
    /// <summary>
    ///     Configures whether checking of the primary key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The same method is available for foreign keys.
    ///     </para>
    ///     <para>
    ///         See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    ///     </para>
    /// </remarks>
    /// <param name="builder">The builder for the operation.</param>
    /// <param name="deferrability">A value indicating whether checking of the constraint can be deferred.</param>
    /// <returns>The same builder so that multiple calls can be chained.</returns>
    public static OperationBuilder<AddPrimaryKeyOperation> HasDeferrability(
        this OperationBuilder<AddPrimaryKeyOperation> builder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(builder, nameof(builder));

        return builder.Annotation(NpgsqlAnnotationNames.Deferrability, deferrability);
    }

    /// <summary>
    ///     Configures whether checking of the unique constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="builder">The builder for the operation.</param>
    /// <param name="deferrability">A value indicating whether checking of the constraint can be deferred.</param>
    /// <returns>The same builder so that multiple calls can be chained.</returns>
    public static OperationBuilder<AddUniqueConstraintOperation> HasDeferrability(
        this OperationBuilder<AddUniqueConstraintOperation> builder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(builder, nameof(builder));

        return builder.Annotation(NpgsqlAnnotationNames.Deferrability, deferrability);
    }
}
