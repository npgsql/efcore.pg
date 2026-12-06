using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Extensions.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Query.Expressions.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Query.ExpressionTranslators.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal.Mapping;
using static Npgsql.EntityFrameworkCore.PostgreSQL.Utilities.Statics;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class NpgsqlSqlTranslatingExpressionVisitor(
    RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
    QueryCompilationContext queryCompilationContext,
    QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
    : RelationalSqlTranslatingExpressionVisitor(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
{
    private readonly QueryCompilationContext _queryCompilationContext = queryCompilationContext;
    private readonly NpgsqlSqlExpressionFactory _sqlExpressionFactory = (NpgsqlSqlExpressionFactory)dependencies.SqlExpressionFactory;
    private readonly IRelationalTypeMappingSource _typeMappingSource = dependencies.TypeMappingSource;
    private readonly NpgsqlJsonPocoTranslator _jsonPocoTranslator
        = ((NpgsqlMemberTranslatorProvider)dependencies.MemberTranslatorProvider).JsonPocoTranslator;

    private readonly RelationalTypeMapping _timestampMapping = dependencies.TypeMappingSource.FindMapping("timestamp without time zone")!;
    private readonly RelationalTypeMapping _timestampTzMapping = dependencies.TypeMappingSource.FindMapping("timestamp with time zone")!;

    private static readonly MethodInfo EscapeLikePatternParameterMethod =
        typeof(NpgsqlSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ConstructLikePatternParameter))!;

    private static readonly MethodInfo ConstructRegexReplacementParameterMethod =
        typeof(NpgsqlSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ConstructRegexReplacementParameter))!;

    // Note: This is the PostgreSQL default and does not need to be explicitly specified
    private const char LikeEscapeChar = '\\';

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression extensionExpression)
        // A collection query over an array may still represent a scalar PostgreSQL array, e.g. after Skip/Take.
        => extensionExpression is ShapedQueryExpression { ResultCardinality: ResultCardinality.Enumerable } shapedQueryExpression
            && shapedQueryExpression.TryExtractArray(out var array)
                ? array
                : base.VisitExtension(extensionExpression);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression unaryExpression)
    {
        switch (unaryExpression.NodeType)
        {
            // We have row value comparison methods such as EF.Functions.GreaterThan, which accept two ValueTuples/Tuples.
            // Since they accept ITuple parameters, the arguments have a Convert node casting up from the concrete argument to ITuple;
            // this node causes translation failure in RelationalSqlTranslatingExpressionVisitor, so unwrap here.
            case ExpressionType.Convert
                when unaryExpression.Type == typeof(ITuple) && unaryExpression.Operand.Type.IsAssignableTo(typeof(ITuple)):
                return Visit(unaryExpression.Operand);

            // We map both IPAddress and NpgsqlInet to PG inet, and translate many methods accepting NpgsqlInet, so ignore casts from
            // IPAddress to NpgsqlInet.
            // On the PostgreSQL side, cidr is also implicitly convertible to inet, and at the ADO.NET level NpgsqlCidr has a similar
            // implicit conversion operator to NpgsqlInet. So remove that cast as well.
            case ExpressionType.Convert
                when unaryExpression.Type == typeof(NpgsqlInet)
                && (unaryExpression.Operand.Type == typeof(IPAddress)
                    || unaryExpression.Operand.Type == typeof(IPNetwork)
#pragma warning disable CS0618 // NpgsqlCidr is obsolete, replaced by .NET IPNetwork
                    || unaryExpression.Operand.Type == typeof(NpgsqlCidr)):
#pragma warning restore CS0618
                return Visit(unaryExpression.Operand);
        }

        if (base.VisitUnary(unaryExpression) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        switch (unaryExpression.NodeType)
        {
            case ExpressionType.ArrayLength:
                if (TranslationFailed(unaryExpression.Operand, Visit(unaryExpression.Operand), out var sqlOperand))
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                // Translate Length on byte[], but only if the type mapping is for bytea.
                // For byte[] mapped to an actual PG array (smallint[]), that's a primitive collection, and ArrayLength gets transformed to
                // Count() which gets translated to cardinality() as usual in NpgsqlQueryableMethodTranslatingExpressionVisitor.
                if (sqlOperand!.Type == typeof(byte[]) && sqlOperand.TypeMapping is NpgsqlByteArrayTypeMapping or null)
                {
                    return _sqlExpressionFactory.Function(
                        "length",
                        [sqlOperand],
                        nullable: true,
                        argumentsPropagateNullability: TrueArrays[1],
                        typeof(int));
                }

                // Attempt to translate Length on a JSON POCO array
                if (_jsonPocoTranslator.TranslateArrayLength(sqlOperand) is SqlExpression translation2)
                {
                    return translation2;
                }

                // Note that Length over PG arrays (not within JSON) gets translated by QueryableMethodTranslatingEV, since arrays are
                // primitive collections
                break;
        }

        // return base.VisitUnary(unaryExpression);
        return QueryCompilationContext.NotTranslatedExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNewArray(NewArrayExpression newArrayExpression)
    {
        if (base.VisitNewArray(newArrayExpression) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        if (newArrayExpression.NodeType is ExpressionType.NewArrayInit)
        {
            var visitedExpressions = new SqlExpression[newArrayExpression.Expressions.Count];
            for (var i = 0; i < newArrayExpression.Expressions.Count; i++)
            {
                if (Visit(newArrayExpression.Expressions[i]) is SqlExpression visited)
                {
                    visitedExpressions[i] = visited;
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }
            }

            return _sqlExpressionFactory.NewArray(visitedExpressions, newArrayExpression.Type);
        }

        return QueryCompilationContext.NotTranslatedExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression binaryExpression)
    {
        Debug.Assert(
            binaryExpression.NodeType != ExpressionType.ArrayIndex,
            "During preprocessing, ArrayIndex and List[] get normalized to ElementAt; see NpgsqlArrayTranslator. Should never see ArrayIndex.");

        // PostgreSQL date subtraction returns an integer number of days; age() returns a calendar period instead.
        // Its month-end handling differs from NodaTime's. Cast to timestamp to avoid time zone-dependent arithmetic.
        if (binaryExpression.NodeType is ExpressionType.Subtract
            && binaryExpression.Left.Type.UnwrapNullableType().FullName == "NodaTime.LocalDate"
                && binaryExpression.Right.Type.UnwrapNullableType().FullName == "NodaTime.LocalDate")
        {
            if (TranslationFailed(binaryExpression.Left, Visit(TryRemoveImplicitConvert(binaryExpression.Left)), out var sqlLeft)
                || TranslationFailed(binaryExpression.Right, Visit(TryRemoveImplicitConvert(binaryExpression.Right)), out var sqlRight))
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            return _sqlExpressionFactory.Function(
                "age",
                [
                    _sqlExpressionFactory.Convert(sqlLeft!, typeof(DateTime), _timestampMapping),
                    _sqlExpressionFactory.Convert(sqlRight!, typeof(DateTime), _timestampMapping)
                ],
                nullable: true,
                argumentsPropagateNullability: TrueArrays[2],
                binaryExpression.Type);

            // Note: many other date/time arithmetic operators are fully supported as-is by PostgreSQL - see NpgsqlSqlExpressionFactory
        }

        // PostgreSQL division over numeric returns a fractional result, but .NET BigInteger division truncates towards zero.
        // div() performs integer division with the same truncation semantics.
        if (binaryExpression.NodeType is ExpressionType.Divide
            && binaryExpression.Left.Type.UnwrapNullableType() == typeof(BigInteger)
            && binaryExpression.Right.Type.UnwrapNullableType() == typeof(BigInteger))
        {
            if (TranslationFailed(binaryExpression.Left, Visit(binaryExpression.Left), out var sqlLeft)
                || TranslationFailed(binaryExpression.Right, Visit(binaryExpression.Right), out var sqlRight))
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            var typeMapping = ExpressionExtensions.InferTypeMapping(sqlLeft!, sqlRight!);

            return _sqlExpressionFactory.Function(
                "div",
                [
                    _sqlExpressionFactory.ApplyTypeMapping(sqlLeft!, typeMapping),
                    _sqlExpressionFactory.ApplyTypeMapping(sqlRight!, typeMapping)
                ],
                nullable: true,
                argumentsPropagateNullability: TrueArrays[2],
                binaryExpression.Type,
                typeMapping);
        }

        return base.VisitBinary(binaryExpression) switch
        {
            // Optimize (x - c) - (y - c) to x - y.
            // This is particularly useful for DateOnly.DayNumber - DateOnly.DayNumber, which is the way to express DateOnly subtraction
            // (the subtraction operator isn't defined over DateOnly in .NET). The translation of x.DayNumber is x - DATE '0001-01-01',
            // so the below is a useful simplification.
            // TODO: As this is a generic mathematical simplification, we should move it to a generic optimization phase in EF Core.
            SqlBinaryExpression
            {
                OperatorType: ExpressionType.Subtract,
                Left: SqlBinaryExpression { OperatorType: ExpressionType.Subtract, Left: var left1, Right: var right1 },
                Right: SqlBinaryExpression { OperatorType: ExpressionType.Subtract, Left: var left2, Right: var right2 }
            } originalBinary when right1.Equals(right2)
                => new SqlBinaryExpression(ExpressionType.Subtract, left1, left2, originalBinary.Type, originalBinary.TypeMapping),

            // A somewhat hacky workaround for #2942.
            // When an optional owned JSON entity is compared to null, we get WHERE (x -> y) IS NULL.
            // The -> operator (returning jsonb) is used rather than ->> (returning text), since an entity type is being extracted, and
            // further JSON operations may need to be composed. However, when the value extracted is a JSON null, a non-NULL jsonb value is
            // returned, and comparing that to relational NULL returns false.
            // Pattern-match this and force the use of ->> by changing the mapping to be a scalar rather than an entity type.
            SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal or ExpressionType.NotEqual,
                Left: JsonScalarExpression { TypeMapping: NpgsqlStructuralJsonTypeMapping } operand,
                Right: SqlConstantExpression { Value: null }
            } binary
                => binary.Update(
                    new JsonScalarExpression(
                        operand.Json, operand.Path, operand.Type, _typeMappingSource.FindMapping("text"), operand.IsNullable),
                    binary.Right),

            SqlBinaryExpression
            {
                OperatorType: ExpressionType.Equal or ExpressionType.NotEqual,
                Left: SqlConstantExpression { Value: null },
                Right: JsonScalarExpression { TypeMapping: NpgsqlStructuralJsonTypeMapping } operand
            } binary
                => binary.Update(
                    binary.Left,
                    new JsonScalarExpression(
                        operand.Json, operand.Path, operand.Type, _typeMappingSource.FindMapping("text"), operand.IsNullable)),

            // Unfortunately EF isn't consistent in its representation of X IS NULL in the SQL tree - sometimes it's a SqlUnaryExpression with Equals,
            // sometimes it's an X = NULL SqlBinaryExpression that later gets transformed to SqlUnaryExpression, in SqlNullabilityProcessor. We recognize
            // both of these here.
            SqlUnaryExpression
            {
                Operand: JsonScalarExpression { TypeMapping: NpgsqlStructuralJsonTypeMapping } operand
            } unary
                => unary.Update(
                     new JsonScalarExpression(
                         operand.Json, operand.Path, operand.Type, _typeMappingSource.FindMapping("text"), operand.IsNullable)),

            var translation => translation
        };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression methodCallExpression)
    {
        var method = methodCallExpression.Method;

        // EF turns inline Concat operands into query roots, but bytea concatenation needs a scalar byte[] constant.
        if (method is { IsGenericMethod: true, Name: nameof(Enumerable.Concat) }
            && method.DeclaringType == typeof(Enumerable)
            && methodCallExpression.Arguments is [var source, InlineQueryRootExpression inlineArray]
            && inlineArray.ElementType == typeof(byte)
            && inlineArray.Values.All(v => v is ConstantExpression)
            && Visit(source) is SqlExpression { TypeMapping: NpgsqlByteArrayTypeMapping })
        {
            return base.VisitMethodCall(
                methodCallExpression.Update(null, [source, Expression.NewArrayInit(typeof(byte), inlineArray.Values)]));
        }

        // Pattern-match: cube.LowerLeft[index] or cube.UpperRight[index]
        // This appears as: get_Item method call on a MemberExpression of LowerLeft/UpperRight.
        // We match this before calling base.VisitMethodCall, because we throw an informative InvalidOperationException when
        // we see LowerLeft/UpperRight, and only support get_Item over those.
        if (methodCallExpression is
            {
                Method.Name: "get_Item",
                Object: MemberExpression
                {
                    Member.Name: nameof(NpgsqlCube.LowerLeft) or nameof(NpgsqlCube.UpperRight)
                } memberExpression
            } && memberExpression.Member.DeclaringType == typeof(NpgsqlCube))
        {
            // Translate the cube instance and index argument
            if (Visit(memberExpression.Expression) is not SqlExpression sqlCubeInstance
                || Visit(methodCallExpression.Arguments[0]) is not SqlExpression sqlIndex)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            // Convert zero-based to one-based index
            // For constants, optimize at translation time; for parameters/columns, add at runtime
            var pgIndex = sqlIndex is SqlConstantExpression { Value: int index }
                ? _sqlExpressionFactory.Constant(index + 1)
                : _sqlExpressionFactory.Add(sqlIndex, _sqlExpressionFactory.Constant(1));

            // Determine which function to call
            var functionName = memberExpression.Member.Name == nameof(NpgsqlCube.LowerLeft)
                ? "cube_ll_coord"
                : "cube_ur_coord";

            return _sqlExpressionFactory.Function(
                functionName,
                [sqlCubeInstance, pgIndex],
                nullable: true,
                argumentsPropagateNullability: TrueArrays[2],
                typeof(double));
        }

        var declaringType = method.DeclaringType;
        var @object = methodCallExpression.Object;
        var arguments = methodCallExpression.Arguments;

        // Modeled JSON arguments aren't scalar SQL expressions, so they can't be handled by the normal method translation path.
        if (declaringType == typeof(NpgsqlJsonDbFunctionsExtensions))
        {
            var translatedArguments = new SqlExpression[arguments.Count];
            for (var i = 0; i < arguments.Count; i++)
            {
                var argument = arguments[i];
#pragma warning disable EF1001 // TranslateProjection() is pubternal
                var projection = argument is MaterializeCollectionNavigationExpression
                    {
                        Subquery: MethodCallExpression { Method: var asQueryable, Arguments: [var collection] }
                    }
                    && asQueryable.IsGenericMethod
                    && asQueryable.GetGenericMethodDefinition() == QueryableMethods.AsQueryable
                        ? Visit(collection)
                        : TranslateProjection(argument, applyDefaultTypeMapping: false);
#pragma warning restore EF1001

                var jsonQuery = projection switch
                {
                    JsonQueryExpression query => query,
                    RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression query } => query,
                    CollectionResultExpression { QueryExpression: JsonQueryExpression query } => query,
                    _ => null
                };

                var translatedArgument = jsonQuery switch
                {
                    { Path.Count: 0 } => jsonQuery.JsonColumn,
                    not null => new JsonScalarExpression(
                        jsonQuery.JsonColumn, jsonQuery.Path, jsonQuery.Type, jsonQuery.JsonColumn.TypeMapping!, jsonQuery.IsNullable),
                    null => projection as SqlExpression
                };

                if (translatedArgument is null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                if (i == 2
                    && method.Name is nameof(NpgsqlJsonDbFunctionsExtensions.JsonExistAny) or nameof(NpgsqlJsonDbFunctionsExtensions.JsonExistAll)
                    && translatedArgument.TypeMapping is NpgsqlJsonTypeMapping { ElementTypeMapping: not null } jsonMapping)
                {
                    var sqlAliasManager = ((RelationalQueryCompilationContext)_queryCompilationContext).SqlAliasManager;
                    var tableAlias = sqlAliasManager.GenerateTableAlias("k");
                    var keys = new PgTableValuedFunctionExpression(
                        tableAlias,
                        jsonMapping.IsJsonb ? "jsonb_array_elements_text" : "json_array_elements_text",
                        [translatedArgument],
                        columnInfos: [new("key")],
                        withOrdinality: false);
                    var arrayMapping = _typeMappingSource.FindMapping(typeof(string[]))!;
                    var aggregate = _sqlExpressionFactory.Function(
                        "array_agg",
                        [new ColumnExpression("key", tableAlias, typeof(string), _typeMappingSource.FindMapping(typeof(string)), nullable: true)],
                        nullable: true,
                        argumentsPropagateNullability: FalseArrays[1],
                        typeof(string[]),
                        arrayMapping);
                    // array_agg returns NULL for empty input, but ?| and ?& need an empty array in that case.
#pragma warning disable EF1001 // SelectExpression constructors are pubternal
                    var select = new SelectExpression(
                        [keys],
                        _sqlExpressionFactory.Coalesce(aggregate, _sqlExpressionFactory.NewArray([], typeof(string[]), arrayMapping)),
                        [],
                        sqlAliasManager);
#pragma warning restore EF1001
                    select.ApplyProjection();
                    var jsonType = _sqlExpressionFactory.Function(
                        jsonMapping.IsJsonb ? "jsonb_typeof" : "json_typeof",
                        [translatedArgument],
                        nullable: true,
                        argumentsPropagateNullability: TrueArrays[1],
                        typeof(string));
                    var nullKeys = _sqlExpressionFactory.OrElse(
                        _sqlExpressionFactory.IsNull(translatedArgument),
                        _sqlExpressionFactory.Equal(jsonType, _sqlExpressionFactory.Constant("null")));
                    translatedArgument = _sqlExpressionFactory.Case(
                        [new CaseWhenClause(nullKeys, _sqlExpressionFactory.Constant(null, typeof(string[]), arrayMapping))],
                        new ScalarSubqueryExpression(select));
                }

                translatedArguments[i] = translatedArgument;
            }

            return Dependencies.MethodCallTranslatorProvider.Translate(
                    Dependencies.Model, null, method, translatedArguments, _queryCompilationContext.Logger)
                ?? QueryCompilationContext.NotTranslatedExpression;
        }

        // .NET substitutions in a Regex.Replace replacement ($1, $&, $$) mean something else to PostgreSQL's regexp_replace, which
        // also reads a backslash as an escape, so the replacement is rewritten before NpgsqlRegexTranslator sees it.
        if (declaringType == typeof(Regex)
            && method is { Name: nameof(Regex.Replace), IsStatic: true }
            && arguments.Count is 3 or 4
            && arguments[0].Type == typeof(string)
            && arguments[1].Type == typeof(string)
            && arguments[2].Type == typeof(string))
        {
            return TranslateRegexReplace(method, arguments);
        }

        if (base.VisitMethodCall(methodCallExpression) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        switch (method.Name)
        {
            // Pattern-match: cube.ToSubset(indexes)
            case nameof(NpgsqlCube.ToSubset)
                when declaringType == typeof(NpgsqlCube)
                    && @object is not null
                    && arguments is [Expression indexes]:
            {
                // Translate cube instance and indexes array
                return Visit(@object) is SqlExpression sqlCubeInstance && Visit(indexes) is SqlExpression sqlIndexes
                    ? TranslateCubeToSubset(sqlCubeInstance, sqlIndexes) ?? QueryCompilationContext.NotTranslatedExpression
                    : QueryCompilationContext.NotTranslatedExpression;
            }

            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-char)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-char)
            // https://learn.microsoft.com/dotnet/api/system.string.contains#system-string-contains(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.contains#system-string-contains(system-char)
            case nameof(string.StartsWith) or nameof(string.EndsWith) or nameof(string.Contains)
                when declaringType == typeof(string)
                    && @object is not null
                    && arguments is [Expression value]:
            {
                return TranslateStartsEndsWithContains(
                    @object,
                    value,
                    method.Name switch
                    {
                        nameof(string.StartsWith) => StartsEndsWithContains.StartsWith,
                        nameof(string.EndsWith) => StartsEndsWithContains.EndsWith,
                        nameof(string.Contains) => StartsEndsWithContains.Contains,
                        _ => throw new UnreachableException()
                    });
            }

            // We translate EF.Functions.JsonPathExists here and not in a method translator since we need to support JsonPathExists over
            // complex and owned JSON properties, which requires special handling.
            case nameof(RelationalDbFunctionsExtensions.JsonPathExists)
                when declaringType == typeof(RelationalDbFunctionsExtensions)
                    && @object is null
                    && arguments is [_, var json, var path]:
            {
                if (Translate(path) is not SqlExpression translatedPath)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

#pragma warning disable EF1001 // TranslateProjection() is pubternal
                var translatedJson = TranslateProjection(json) switch
                {
                    // The JSON argument is a scalar string property
                    SqlExpression scalar => scalar,

                    // The JSON argument is a complex or owned JSON property
                    RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression { JsonColumn: var c } } => c,

                    _ => null
                };
#pragma warning restore EF1001

                return translatedJson is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Function(
                        "JSON_EXISTS",
                        [translatedJson, translatedPath],
                        nullable: true,
                        // Note that JSON_EXISTS() does propagate nullability; however, our query pipeline assumes that if
                        // arguments propagate nullability, that's the *only* reason for the function to return null; this means that
                        // if the arguments are non-nullable, the IS NOT NULL wrapping check can be optimized away.
                        argumentsPropagateNullability: [false, false],
                        typeof(bool));
            }
        }

        return QueryCompilationContext.NotTranslatedExpression;
    }

    private SqlExpression? TranslateCubeToSubset(SqlExpression cubeExpression, SqlExpression indexesExpression)
    {
        SqlExpression convertedIndexes;

        switch (indexesExpression)
        {
            // Parameters or columns - create subquery to convert 0-based to 1-based at runtime
            case SqlParameterExpression or ColumnExpression:
            {
                // Apply type mapping to the indexes array
                var intArrayTypeMapping = _typeMappingSource.FindMapping(typeof(int[]))!;
                var typedIndexes = _sqlExpressionFactory.ApplyTypeMapping(indexesExpression, intArrayTypeMapping);

                // Generate table alias and create unnest table
                var tableAlias = ((RelationalQueryCompilationContext)_queryCompilationContext).SqlAliasManager.GenerateTableAlias("u");
                var unnestTable = new PgUnnestExpression(tableAlias, typedIndexes, "x", withOrdinality: false);

                // Create column reference for unnested value
                var intTypeMapping = _typeMappingSource.FindMapping(typeof(int))!;
                var xColumn = new ColumnExpression("x", tableAlias, typeof(int), intTypeMapping, nullable: false);

                // Create increment expression: x + 1
                var xPlusOne = _sqlExpressionFactory.Add(xColumn, _sqlExpressionFactory.Constant(1, intTypeMapping));

                // Create array_agg(x + 1) function
                var arrayAggFunction = _sqlExpressionFactory.Function(
                    "array_agg",
                    [xPlusOne],
                    nullable: true,
                    argumentsPropagateNullability: new[] { true },
                    typeof(int[]),
                    intArrayTypeMapping);

                // Construct SelectExpression
#pragma warning disable EF1001 // SelectExpression constructors are pubternal
                var selectExpression = new SelectExpression(
                    [unnestTable],
                    arrayAggFunction,
                    [],
                    ((RelationalQueryCompilationContext)_queryCompilationContext).SqlAliasManager);
#pragma warning restore EF1001

                // Finalize and wrap in ScalarSubqueryExpression
                selectExpression.ApplyProjection();
                convertedIndexes = new ScalarSubqueryExpression(selectExpression);
                break;
            }

            // Constant arrays - convert directly at compile time
            case SqlConstantExpression { Value: int[] constantArray }:
            {
                var oneBasedValues = constantArray.Select(i => i + 1).ToArray();
                convertedIndexes = _sqlExpressionFactory.Constant(oneBasedValues);
                break;
            }

            // Inline arrays (new[] { ... }) - convert each element
            case PgNewArrayExpression { Expressions: var expressions }:
            {
                var convertedExpressions = expressions
                    .Select(e => e is SqlConstantExpression { Value: int index }
                        ? _sqlExpressionFactory.Constant(index + 1)  // Constant element
                        : _sqlExpressionFactory.Add(e, _sqlExpressionFactory.Constant(1)))  // Non-constant element
                    .ToArray();
                convertedIndexes = _sqlExpressionFactory.NewArray(convertedExpressions, typeof(int[]));
                break;
            }

            default:
                // Unexpected case - cannot translate
                return null;
        }

        // Build final cube_subset function call
        return _sqlExpressionFactory.Function(
            "cube_subset",
            [cubeExpression, convertedIndexes],
            nullable: true,
            argumentsPropagateNullability: TrueArrays[2],
            typeof(NpgsqlCube),
            _typeMappingSource.FindMapping(typeof(NpgsqlCube)));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNew(NewExpression newExpression)
    {
        var visitedNewExpression = base.VisitNew(newExpression);

        if (visitedNewExpression != QueryCompilationContext.NotTranslatedExpression)
        {
            return visitedNewExpression;
        }

        // We translate new ValueTuple<T1, T2...>(x, y...) to a SQL row value expression: (x, y).
        // This is notably done to support row value comparisons: WHERE (x, y) > (3, 4) (see e.g. NpgsqlDbFunctionsExtensions.GreaterThan)
        if (newExpression.Type.IsAssignableTo(typeof(ITuple)))
        {
            return TryTranslateArguments(out var sqlArguments)
                ? new PgRowValueExpression(sqlArguments, newExpression.Type)
                : QueryCompilationContext.NotTranslatedExpression;
        }

        var constructor = newExpression.Constructor;

        // Translate new DateTime(...) -> make_timestamp/make_date
        if (constructor?.DeclaringType == typeof(DateTime))
        {
            switch (newExpression.Arguments)
            {
                // https://learn.microsoft.com/dotnet/api/system.datetime.-ctor#system-datetime-ctor(system-int32-system-int32-system-int32)
                case [var year, var month, var day]
                    when year.Type == typeof(int) && month.Type == typeof(int) && day.Type == typeof(int):
                {
                    return TryTranslateArguments(out var sqlArguments)
                        ? _sqlExpressionFactory.Function(
                            "make_date", sqlArguments, nullable: true, TrueArrays[3], typeof(DateTime), _timestampMapping)
                        : QueryCompilationContext.NotTranslatedExpression;
                }

                // https://learn.microsoft.com/dotnet/api/system.datetime.-ctor#system-datetime-ctor(system-int32-system-int32-system-int32-system-int32-system-int32-system-int32)
                case [var year, var month, var day, var hour, var minute, var second]
                    when year.Type == typeof(int) && month.Type == typeof(int) && day.Type == typeof(int)
                        && hour.Type == typeof(int) && minute.Type == typeof(int) && second.Type == typeof(int):
                {
                    if (!TryTranslateArguments(out var sqlArguments))
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    // DateTime's second component is an int, but PostgreSQL's MAKE_TIMESTAMP accepts a double precision
                    sqlArguments[5] = _sqlExpressionFactory.Convert(sqlArguments[5], typeof(double));

                    return _sqlExpressionFactory.Function(
                        "make_timestamp", sqlArguments, nullable: true, TrueArrays[6], typeof(DateTime), _timestampMapping);
                }

                // https://learn.microsoft.com/dotnet/api/system.datetime.-ctor#system-datetime-ctor(system-int32-system-int32-system-int32-system-int32-system-int32-system-int32-system-datetimekind)
                case [var year, var month, var day, var hour, var minute, var second, ConstantExpression { Value: DateTimeKind kind }]
                    when year.Type == typeof(int) && month.Type == typeof(int) && day.Type == typeof(int)
                        && hour.Type == typeof(int) && minute.Type == typeof(int) && second.Type == typeof(int):
                {
                    if (!TryTranslateArguments(out var sqlArguments))
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    // DateTime's second component is an int, but PostgreSQL's make_timestamp/make_timestamptz accepts a double precision.
                    // Also chop off the last Kind argument which does not get sent to PostgreSQL
                    var rewrittenArguments = new List<SqlExpression>
                    {
                        sqlArguments[0],
                        sqlArguments[1],
                        sqlArguments[2],
                        sqlArguments[3],
                        sqlArguments[4],
                        _sqlExpressionFactory.Convert(sqlArguments[5], typeof(double))
                    };

                    if (kind == DateTimeKind.Utc)
                    {
                        rewrittenArguments.Add(_sqlExpressionFactory.Constant("UTC"));
                    }

                    return _sqlExpressionFactory.Function(
                        kind == DateTimeKind.Utc ? "make_timestamptz" : "make_timestamp",
                        rewrittenArguments,
                        nullable: true,
                        TrueArrays[rewrittenArguments.Count],
                        typeof(DateTime),
                        kind == DateTimeKind.Utc ? _timestampTzMapping : _timestampMapping);
                }
            }
        }

        // Translate new DateOnly(...) -> make_date
        if (constructor?.DeclaringType == typeof(DateOnly))
        {
            if (newExpression.Arguments is [var year, var month, var day]
                && year.Type == typeof(int) && month.Type == typeof(int) && day.Type == typeof(int))
            {
                return TryTranslateArguments(out var sqlArguments)
                    ? _sqlExpressionFactory.Function(
                        "make_date", sqlArguments, nullable: true, TrueArrays[3], typeof(DateOnly))
                    : QueryCompilationContext.NotTranslatedExpression;
            }
        }

        // Translate new NpgsqlCube(...) -> cube(...)
        if (constructor?.DeclaringType == typeof(NpgsqlCube))
        {
            if (!TryTranslateArguments(out var sqlArguments))
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            var cubeTypeMapping = _typeMappingSource.FindMapping(typeof(NpgsqlCube));
            var cubeParameters = constructor.GetParameters();

            // Distinguish constructor overloads by parameter patterns
            switch (cubeParameters)
            {
                case [var pCoords] when pCoords.ParameterType.IsAssignableFrom(typeof(double))
                    || typeof(IEnumerable<double>).IsAssignableFrom(pCoords.ParameterType):
                    // NpgsqlCube(double coord) or NpgsqlCube(IEnumerable<double> coords)
                case [var pCoord1, var pCoord2] when pCoord1.ParameterType.IsAssignableFrom(typeof(double))
                    && pCoord2.ParameterType.IsAssignableFrom(typeof(double)):
                    // NpgsqlCube(double coord1, double coord2)
                case [var pLowerLeft, var pUpperRight]
                    when typeof(IEnumerable<double>).IsAssignableFrom(pLowerLeft.ParameterType)
                        && typeof(IEnumerable<double>).IsAssignableFrom(pUpperRight.ParameterType):
                    // NpgsqlCube(IEnumerable<double> lowerLeft, IEnumerable<double> upperRight)
                case [var pCube, var pCoord] when pCube.ParameterType.IsAssignableFrom(typeof(NpgsqlCube))
                    && pCoord.ParameterType.IsAssignableFrom(typeof(double)):
                    // NpgsqlCube(NpgsqlCube cube, double coord)
                case [var pCube2, var pCoord12, var pCoord22]
                    when pCube2.ParameterType.IsAssignableFrom(typeof(NpgsqlCube))
                        && pCoord12.ParameterType.IsAssignableFrom(typeof(double))
                        && pCoord22.ParameterType.IsAssignableFrom(typeof(double)):
                    // NpgsqlCube(NpgsqlCube cube, double coord1, double coord2)
                    // All cases fallthrough to single cube() expression
                    // cube() is a STRICT function - returns NULL if any argument is NULL
                    return _sqlExpressionFactory.Function(
                        "cube",
                        sqlArguments,
                        nullable: true,
                        argumentsPropagateNullability: TrueArrays[sqlArguments.Length],
                        typeof(NpgsqlCube),
                        cubeTypeMapping);
            }
        }

        return QueryCompilationContext.NotTranslatedExpression;

        bool TryTranslateArguments(out SqlExpression[] sqlArguments)
        {
            sqlArguments = new SqlExpression[newExpression.Arguments.Count];
            for (var i = 0; i < sqlArguments.Length; i++)
            {
                var argument = newExpression.Arguments[i];
                if (TranslationFailed(argument, Visit(argument), out var sqlArgument))
                {
                    return false;
                }

                sqlArguments[i] = sqlArgument!;
            }

            return true;
        }
    }

    #region Regex.Replace

    private Expression TranslateRegexReplace(MethodInfo method, IReadOnlyList<Expression> arguments)
    {
        var translatedArguments = new SqlExpression[arguments.Count];
        for (var i = 0; i < arguments.Count; i++)
        {
            if (Visit(arguments[i]) is not SqlExpression translatedArgument)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            translatedArguments[i] = translatedArgument;
        }

        // Options that aren't a constant are refused by NpgsqlRegexTranslator; here they only matter for numbering the groups.
        var options = translatedArguments is [_, _, _, SqlConstantExpression { Value: RegexOptions o }] ? o : RegexOptions.None;
        var pattern = translatedArguments[1];
        var constantPattern = pattern is SqlConstantExpression { Value: string p } ? p : null;

        SqlExpression? replacement = translatedArguments[2] switch
        {
            SqlConstantExpression { Value: string value } constant
                => NpgsqlRegexTranslator.TranslateReplacement(
                        value,
                        constantPattern is not null && value.Contains('$')
                            ? NpgsqlRegexTranslator.TryParsePattern(constantPattern, options)
                            : null) is { } rewritten
                    ? new SqlConstantExpression(rewritten, typeof(string), constant.TypeMapping)
                    : null,

            SqlParameterExpression parameter => RegisterRegexReplacementParameter(parameter, pattern, constantPattern, options),

            // .NET throws for a null replacement; regexp_replace returns NULL
            SqlConstantExpression { Value: null } constant => constant,

            // A replacement computed in the database can't be rewritten
            _ => null
        };

        if (replacement is null)
        {
            AddTranslationErrorDetails(
                "Regex.Replace can only be translated when the replacement is a constant or a parameter, and when it doesn't use a"
                + " substitution that PostgreSQL's regexp_replace has no equivalent for: $`, $', $+, $_, a named group, or a group above 9."
                + " A constant replacement that refers to a group also needs a constant pattern.");
            return QueryCompilationContext.NotTranslatedExpression;
        }

        translatedArguments[2] = replacement;

        return Dependencies.MethodCallTranslatorProvider.Translate(
                Dependencies.Model, null, method, translatedArguments, _queryCompilationContext.Logger)
            ?? QueryCompilationContext.NotTranslatedExpression;
    }

    private SqlParameterExpression RegisterRegexReplacementParameter(
        SqlParameterExpression replacement,
        SqlExpression pattern,
        string? constantPattern,
        RegexOptions options)
    {
        // Whether $n is a substitution depends on the groups of the pattern, so the name of the rewritten parameter tells apart
        // the patterns it is rewritten for: by their highest group number for a constant, or by the pattern parameter.
        var patternParameterName = (pattern as SqlParameterExpression)?.Name;
        var name = patternParameterName is not null
            ? $"{replacement.Name}_{patternParameterName}_regex{(options is RegexOptions.None ? "" : ((int)options).ToString(CultureInfo.InvariantCulture))}"
            : constantPattern is not null && NpgsqlRegexTranslator.TryParsePattern(constantPattern, options) is { } regex
                ? $"{replacement.Name}_regex{regex.GetGroupNumbers().Max().ToString(CultureInfo.InvariantCulture)}"
                : $"{replacement.Name}_regex";

        var lambda = Expression.Lambda(
            Expression.Call(
                ConstructRegexReplacementParameterMethod,
                QueryCompilationContext.QueryContextParameter,
                Expression.Constant(replacement.Name),
                Expression.Constant(patternParameterName, typeof(string)),
                Expression.Constant(constantPattern, typeof(string)),
                Expression.Constant(options)),
            QueryCompilationContext.QueryContextParameter);

        var rewrittenParameter = _queryCompilationContext.RegisterRuntimeParameter(name, lambda);

        return new SqlParameterExpression(rewrittenParameter.Name!, rewrittenParameter.Type, replacement.TypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static string? ConstructRegexReplacementParameter(
        QueryContext queryContext,
        string replacementParameterName,
        string? patternParameterName,
        string? pattern,
        RegexOptions options)
    {
        if (queryContext.Parameters[replacementParameterName] is not string replacement)
        {
            return null;
        }

        if (patternParameterName is not null)
        {
            pattern = queryContext.Parameters[patternParameterName] as string;
        }

        // Only a $ can refer to a group, so the pattern doesn't need parsing otherwise
        var regex = pattern is not null && replacement.Contains('$')
            ? NpgsqlRegexTranslator.TryParsePattern(pattern, options)
            : null;

        return NpgsqlRegexTranslator.TranslateReplacement(replacement, regex)
            ?? throw new InvalidOperationException(
                "The Regex.Replace replacement uses a substitution that PostgreSQL's regexp_replace has no equivalent for: $`, $', $+,"
                + " $_, a named group, a group above 9, or a group of a pattern that .NET can't parse.");
    }

    #endregion Regex.Replace

    #region StartsWith/EndsWith/Contains

    private Expression TranslateStartsEndsWithContains(Expression instance, Expression pattern, StartsEndsWithContains methodType)
    {
        if (Visit(instance) is not SqlExpression translatedInstance || Visit(pattern) is not SqlExpression translatedPattern)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        var stringTypeMapping = translatedPattern.Type == typeof(char)
            ? translatedInstance.TypeMapping ?? _typeMappingSource.FindMapping(typeof(string))
            : ExpressionExtensions.InferTypeMapping(translatedInstance, translatedPattern);

        translatedInstance = _sqlExpressionFactory.ApplyTypeMapping(translatedInstance, stringTypeMapping);
        translatedPattern = translatedPattern.Type == typeof(char)
            ? NpgsqlStringMethodTranslator.TranslateCharArgument(translatedPattern, _sqlExpressionFactory)
            : _sqlExpressionFactory.ApplyTypeMapping(translatedPattern, stringTypeMapping);

        switch (translatedPattern)
        {
            case SqlConstantExpression patternConstant:
            {
                // The pattern is constant. Aside from null and empty string, we escape all special characters (%, _, \) and send a
                // simple LIKE
                return patternConstant.Value?.ToString() switch
                {
                    null => _sqlExpressionFactory.Like(
                        translatedInstance,
                        _sqlExpressionFactory.Constant(null, typeof(string), stringTypeMapping)),

                    // In .NET, all strings start with/end with/contain the empty string, but SQL LIKE return false for empty patterns.
                    // Return % which always matches instead.
                    // Note that we don't just return a true constant, since null strings shouldn't match even an empty string
                    // (but SqlNullabilityProcess will convert this to a true constant if the instance is non-nullable)
                    "" => _sqlExpressionFactory.Like(translatedInstance, _sqlExpressionFactory.Constant("%")),

                    string s => _sqlExpressionFactory.Like(
                        translatedInstance,
                        _sqlExpressionFactory.Constant(
                            methodType switch
                            {
                                StartsEndsWithContains.StartsWith => EscapeLikePattern(s) + '%',
                                StartsEndsWithContains.EndsWith => '%' + EscapeLikePattern(s),
                                StartsEndsWithContains.Contains => $"%{EscapeLikePattern(s)}%",

                                _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
                            }))
                };
            }

            case SqlParameterExpression patternParameter:
            {
                // The pattern is a parameter, register a runtime parameter that will contain the rewritten LIKE pattern, where
                // all special characters have been escaped.
                var lambda = Expression.Lambda(
                    Expression.Call(
                        EscapeLikePatternParameterMethod,
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(patternParameter.Name),
                        Expression.Constant(methodType)),
                    QueryCompilationContext.QueryContextParameter);

                var escapedPatternParameter =
                    _queryCompilationContext.RegisterRuntimeParameter(
                        $"{patternParameter.Name}_{methodType.ToString().ToLower(CultureInfo.InvariantCulture)}", lambda);

                return _sqlExpressionFactory.Like(
                    translatedInstance,
                    new SqlParameterExpression(escapedPatternParameter.Name!, escapedPatternParameter.Type, stringTypeMapping));
            }

            default:
                // The pattern is a column or a complex expression; the possible special characters in the pattern cannot be escaped,
                // preventing us from translating to LIKE.
                switch (methodType)
                {
                    // For StartsWith/EndsWith, use LEFT or RIGHT instead to extract substring and compare:
                    // WHERE instance IS NOT NULL AND pattern IS NOT NULL AND LEFT(instance, LEN(pattern)) = pattern
                    // This is less efficient than LIKE (i.e. StartsWith does an index scan instead of seek), but we have no choice.
                    case StartsEndsWithContains.StartsWith or StartsEndsWithContains.EndsWith:
                        var translation =
                            _sqlExpressionFactory.Function(
                                methodType is StartsEndsWithContains.StartsWith ? "left" : "right",
                                [
                                    translatedInstance,
                                    _sqlExpressionFactory.Function(
                                        "length", [translatedPattern], nullable: true,
                                        argumentsPropagateNullability: [true], typeof(int))
                                ], nullable: true, argumentsPropagateNullability: [true, true], typeof(string),
                                stringTypeMapping);

                        // LEFT/RIGHT of a citext return a text, so for non-default text mappings we apply an explicit cast.
                        if (translatedInstance.TypeMapping is { StoreType: not "text" })
                        {
                            translation = _sqlExpressionFactory.Convert(translation, typeof(string), translatedInstance.TypeMapping);
                        }

                        // We compensate for the case where both the instance and the pattern are null (null.StartsWith(null)); a simple
                        // equality would yield true in that case, but we want false.
                        return
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(translatedInstance),
                                _sqlExpressionFactory.AndAlso(
                                    _sqlExpressionFactory.IsNotNull(translatedPattern),
                                    _sqlExpressionFactory.Equal(translation, translatedPattern)));

                    // For Contains, just use strpos and check if the result is greater than 0. Note that strpos returns 1 when the pattern
                    // is an empty string, just like .NET Contains (so no need to compensate)
                    case StartsEndsWithContains.Contains:
                        return
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(translatedInstance),
                                _sqlExpressionFactory.AndAlso(
                                    _sqlExpressionFactory.IsNotNull(translatedPattern),
                                    _sqlExpressionFactory.GreaterThan(
                                        _sqlExpressionFactory.Function(
                                            "strpos", [translatedInstance, translatedPattern], nullable: true,
                                            argumentsPropagateNullability: [true, true], typeof(int)),
                                        _sqlExpressionFactory.Constant(0))));

                    default:
                        throw new UnreachableException();
                }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static string? ConstructLikePatternParameter(
        QueryContext queryContext,
        string baseParameterName,
        StartsEndsWithContains methodType)
        => queryContext.Parameters[baseParameterName]?.ToString() switch
        {
            null => null,

            // In .NET, all strings start/end with the empty string, but SQL LIKE return false for empty patterns.
            // Return % which always matches instead.
            "" => "%",

            string s => methodType switch
            {
                StartsEndsWithContains.StartsWith => EscapeLikePattern(s) + '%',
                StartsEndsWithContains.EndsWith => '%' + EscapeLikePattern(s),
                StartsEndsWithContains.Contains => $"%{EscapeLikePattern(s)}%",
                _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
            }
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public enum StartsEndsWithContains
    {
        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        StartsWith,

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        EndsWith,

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        Contains
    }

    private static bool IsLikeWildChar(char c)
        => c is '%' or '_';

    private static string EscapeLikePattern(string pattern)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (IsLikeWildChar(c) || c == LikeEscapeChar)
            {
                builder.Append(LikeEscapeChar);
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    #endregion StartsWith/EndsWith/Contains

    #region GREATEST/LEAST

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override SqlExpression GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://www.postgresql.org/docs/current/functions-conditional.html#FUNCTIONS-GREATEST-LEAST
        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // If one or more arguments aren't NULL, then NULL arguments are ignored during comparison.
        // If all arguments are NULL, then GREATEST returns NULL.
        return _sqlExpressionFactory.Function(
            "GREATEST", expressions, nullable: true, Enumerable.Repeat(false, expressions.Count), resultType, resultTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override SqlExpression GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://www.postgresql.org/docs/current/functions-conditional.html#FUNCTIONS-GREATEST-LEAST
        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // If one or more arguments aren't NULL, then NULL arguments are ignored during comparison.
        // If all arguments are NULL, then LEAST returns NULL.
        return _sqlExpressionFactory.Function(
            "LEAST", expressions, nullable: true, Enumerable.Repeat(false, expressions.Count), resultType, resultTypeMapping);
    }

    #endregion GREATEST/LEAST

    #region Copied from RelationalSqlTranslatingExpressionVisitor

    private static Expression TryRemoveImplicitConvert(Expression expression)
    {
        if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression)
        {
            var innerType = unaryExpression.Operand.Type.UnwrapNullableType();
            if (innerType.IsEnum)
            {
                innerType = Enum.GetUnderlyingType(innerType);
            }

            var convertedType = unaryExpression.Type.UnwrapNullableType();

            if (innerType == convertedType
                || (convertedType == typeof(int)
                    && (innerType == typeof(byte)
                        || innerType == typeof(sbyte)
                        || innerType == typeof(char)
                        || innerType == typeof(short)
                        || innerType == typeof(ushort))))
            {
                return TryRemoveImplicitConvert(unaryExpression.Operand);
            }
        }

        return expression;
    }

    [DebuggerStepThrough]
    private static bool TranslationFailed(Expression? original, Expression? translation, out SqlExpression? castTranslation)
    {
        if (original is not null && !(translation is SqlExpression))
        {
            castTranslation = null;
            return true;
        }

        castTranslation = translation as SqlExpression;
        return false;
    }

    #endregion Copied from RelationalSqlTranslatingExpressionVisitor
}
