// Temporary copy of the ON UPDATE API that Entity Framework Core 12 has built in (dotnet/efcore#39949)
// Delete this file once repository is updated to target EF Core 12

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Extension methods for configuring the <c>ON UPDATE</c> action of foreign key constraints.
/// </summary>
/// <remarks>
///     These have the same signatures as the methods introduced in Entity Framework Core 12.
/// </remarks>
public static class NpgsqlForeignKeyOnUpdateExtensions
{
    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder OnUpdate(this ReferenceCollectionBuilder referenceCollectionBuilder, ReferentialAction onUpdateAction)
    {
        Check.NotNull(referenceCollectionBuilder);

        referenceCollectionBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> OnUpdate<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)OnUpdate((ReferenceCollectionBuilder)referenceCollectionBuilder, onUpdateAction);

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder OnUpdate(this ReferenceReferenceBuilder referenceReferenceBuilder, ReferentialAction onUpdateAction)
    {
        Check.NotNull(referenceReferenceBuilder);

        referenceReferenceBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> OnUpdate<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)OnUpdate((ReferenceReferenceBuilder)referenceReferenceBuilder, onUpdateAction);

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder OnUpdate(this OwnershipBuilder ownershipBuilder, ReferentialAction onUpdateAction)
    {
        Check.NotNull(ownershipBuilder);

        ownershipBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <remarks>
    ///     This only affects the foreign key constraint in the database. See
    ///     https://www.postgresql.org/docs/current/sql-createtable.html for more information.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder<TEntity, TDependentEntity> OnUpdate<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)OnUpdate((OwnershipBuilder)ownershipBuilder, onUpdateAction);

    /// <summary>
    ///     Configures the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform, or <see langword="null" /> to reset it.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? OnUpdate(
        this IConventionForeignKeyBuilder relationship,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetOnUpdate(onUpdateAction, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetOnUpdateAction(onUpdateAction, fromDataAnnotation);

        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the <c>ON UPDATE</c> action of the foreign key constraint can be set
    ///     from the current configuration source.
    /// </summary>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform, or <see langword="null" /> to reset it.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetOnUpdate(
        this IConventionForeignKeyBuilder relationship,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
    {
        Check.NotNull(relationship);

        return relationship.CanSetAnnotation(NpgsqlAnnotationNames.OnUpdateAction, onUpdateAction, fromDataAnnotation);
    }

    /// <summary>
    ///     Returns the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <c>ON UPDATE</c> action of the foreign key constraint.</returns>
    public static ReferentialAction GetOnUpdateAction(this IReadOnlyForeignKey foreignKey)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : (ReferentialAction?)foreignKey[NpgsqlAnnotationNames.OnUpdateAction] ?? ReferentialAction.NoAction;

    /// <summary>
    ///     Sets the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="onUpdateAction">The value to set.</param>
    public static void SetOnUpdateAction(this IMutableForeignKey foreignKey, ReferentialAction? onUpdateAction)
        => foreignKey.SetOrRemoveAnnotation(NpgsqlAnnotationNames.OnUpdateAction, onUpdateAction);

    /// <summary>
    ///     Sets the action applied to dependent rows when the referenced principal key is updated in the database.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="onUpdateAction">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    public static ReferentialAction? SetOnUpdateAction(
        this IConventionForeignKey foreignKey,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
        => (ReferentialAction?)foreignKey.SetOrRemoveAnnotation(
            NpgsqlAnnotationNames.OnUpdateAction, onUpdateAction, fromDataAnnotation)?.Value;

    /// <summary>
    ///     Returns the <see cref="ConfigurationSource" /> for the <c>ON UPDATE</c> action of the foreign key constraint.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" />.</returns>
    public static ConfigurationSource? GetOnUpdateActionConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(NpgsqlAnnotationNames.OnUpdateAction)?.GetConfigurationSource();
}
