// Delete this file when targeting Entity Framework Core 12, which has the same API built in (dotnet/efcore#39443):
// ConstraintDeferrability, HasDeferrability/GetDeferrability/SetDeferrability for foreign keys, and the deferrability
// parameter of MigrationBuilder.AddForeignKey and CreateTableBuilder.ForeignKey.
// After deleting it, foreign key deferrability comes from EF: read AddForeignKeyOperation.Deferrability in
// NpgsqlMigrationsSqlGenerator instead of the Npgsql:Deferrability annotation, scaffold it as
// RelationalAnnotationNames.Deferrability in NpgsqlDatabaseModelFactory, and remove the foreign key parts of
// NpgsqlAnnotationProvider, NpgsqlAnnotationCodeGenerator, NpgsqlRuntimeModelConvention,
// NpgsqlCSharpRuntimeAnnotationCodeGenerator and NpgsqlModelValidator. Key deferrability is Npgsql-specific and stays.

using Microsoft.EntityFrameworkCore.Migrations.Operations.Builders;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Indicates whether checking of a database constraint can be deferred until the end of the transaction,
///     as defined by the SQL standard (<c>[NOT] DEFERRABLE INITIALLY {IMMEDIATE | DEFERRED}</c>).
/// </summary>
/// <remarks>
///     <para>
///         PostgreSQL supports deferrable foreign key, primary key and unique constraints, but not deferrable unique indexes.
///     </para>
///     <para>
///         This type has the same name, namespace and values as the type introduced in Entity Framework Core 12, and will be
///         replaced by it once this provider targets Entity Framework Core 12.
///     </para>
///     <para>
///         See https://www.postgresql.org/docs/current/sql-createtable.html and
///         https://www.postgresql.org/docs/current/sql-set-constraints.html for more information.
///     </para>
/// </remarks>
public enum ConstraintDeferrability
{
    /// <summary>
    ///     The constraint is checked immediately after every statement, and checking cannot be deferred (<c>NOT DEFERRABLE</c>).
    ///     This is the default.
    /// </summary>
    NotDeferrable = 0,

    /// <summary>
    ///     The constraint is checked immediately after every statement by default, but checking can be deferred to the
    ///     end of the transaction with <c>SET CONSTRAINTS ... DEFERRED</c> (<c>DEFERRABLE INITIALLY IMMEDIATE</c>).
    /// </summary>
    DeferrableInitiallyImmediate = 1,

    /// <summary>
    ///     The constraint is checked at the end of the transaction (<c>DEFERRABLE INITIALLY DEFERRED</c>).
    /// </summary>
    DeferrableInitiallyDeferred = 2
}

/// <summary>
///     Extension methods for configuring the deferrability of foreign key constraints.
/// </summary>
/// <remarks>
///     These have the same signatures as the methods introduced in Entity Framework Core 12.
/// </remarks>
public static class NpgsqlForeignKeyDeferrabilityExtensions
{
    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder HasDeferrability(
        this ReferenceCollectionBuilder referenceCollectionBuilder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(referenceCollectionBuilder, nameof(referenceCollectionBuilder));

        referenceCollectionBuilder.Metadata.SetDeferrability(deferrability);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> HasDeferrability<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)HasDeferrability(
            (ReferenceCollectionBuilder)referenceCollectionBuilder, deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder HasDeferrability(
        this ReferenceReferenceBuilder referenceReferenceBuilder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(referenceReferenceBuilder, nameof(referenceReferenceBuilder));

        referenceReferenceBuilder.Metadata.SetDeferrability(deferrability);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> HasDeferrability<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)HasDeferrability(
            (ReferenceReferenceBuilder)referenceReferenceBuilder, deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder HasDeferrability(
        this OwnershipBuilder ownershipBuilder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(ownershipBuilder, nameof(ownershipBuilder));

        ownershipBuilder.Metadata.SetDeferrability(deferrability);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder<TEntity, TDependentEntity> HasDeferrability<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)HasDeferrability(
            (OwnershipBuilder)ownershipBuilder, deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? HasDeferrability(
        this IConventionForeignKeyBuilder relationship,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetDeferrability(deferrability, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetDeferrability(deferrability, fromDataAnnotation);

        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the deferrability of the foreign key constraint can be set
    ///     from the current configuration source.
    /// </summary>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetDeferrability(
        this IConventionForeignKeyBuilder relationship,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
    {
        Check.NotNull(relationship, nameof(relationship));

        return relationship.CanSetAnnotation(NpgsqlAnnotationNames.Deferrability, deferrability, fromDataAnnotation);
    }

    /// <summary>
    ///     Returns whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The deferrability of the foreign key constraint.</returns>
    public static ConstraintDeferrability GetDeferrability(this IReadOnlyForeignKey foreignKey)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : (ConstraintDeferrability?)foreignKey[NpgsqlAnnotationNames.Deferrability] ?? ConstraintDeferrability.NotDeferrable;

    /// <summary>
    ///     Sets whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="deferrability">The value to set.</param>
    public static void SetDeferrability(this IMutableForeignKey foreignKey, ConstraintDeferrability? deferrability)
        => foreignKey.SetOrRemoveAnnotation(NpgsqlAnnotationNames.Deferrability, deferrability);

    /// <summary>
    ///     Sets whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     See https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="deferrability">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    public static ConstraintDeferrability? SetDeferrability(
        this IConventionForeignKey foreignKey,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
        => (ConstraintDeferrability?)foreignKey.SetOrRemoveAnnotation(
            NpgsqlAnnotationNames.Deferrability, deferrability, fromDataAnnotation)?.Value;

    /// <summary>
    ///     Returns the <see cref="ConfigurationSource" /> for the deferrability of the foreign key constraint.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" />.</returns>
    public static ConfigurationSource? GetDeferrabilityConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(NpgsqlAnnotationNames.Deferrability)?.GetConfigurationSource();

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <remarks>
    ///     Entity Framework Core 12 replaces this with the <c>deferrability</c> parameter of <c>AddForeignKey</c> and <c>ForeignKey</c>.
    /// </remarks>
    /// <param name="builder">The builder for the operation.</param>
    /// <param name="deferrability">A value indicating whether checking of the constraint can be deferred.</param>
    /// <returns>The same builder so that multiple calls can be chained.</returns>
    public static OperationBuilder<AddForeignKeyOperation> HasDeferrability(
        this OperationBuilder<AddForeignKeyOperation> builder,
        ConstraintDeferrability deferrability)
    {
        Check.NotNull(builder, nameof(builder));

        return builder.Annotation(NpgsqlAnnotationNames.Deferrability, deferrability);
    }
}
