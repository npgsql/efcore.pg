using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Query.Expressions.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal;
using static Npgsql.EntityFrameworkCore.PostgreSQL.Utilities.Statics;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Query.ExpressionTranslators.Internal;

/// <summary>
///     Translates Regex method calls into their corresponding PostgreSQL equivalent for database-side processing.
/// </summary>
/// <remarks>
///     http://www.postgresql.org/docs/current/static/functions-matching.html
/// </remarks>
public class NpgsqlRegexTranslator : IMethodCallTranslator
{
    private const RegexOptions UnsupportedRegexOptions = RegexOptions.RightToLeft | RegexOptions.ECMAScript;

    private readonly NpgsqlSqlExpressionFactory _sqlExpressionFactory;
    private readonly bool _supportRegexCount;
    private readonly NpgsqlTypeMappingSource _typeMappingSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public NpgsqlRegexTranslator(
        NpgsqlTypeMappingSource typeMappingSource,
        NpgsqlSqlExpressionFactory sqlExpressionFactory,
        bool supportRegexCount)
    {
        _sqlExpressionFactory = sqlExpressionFactory;
        _supportRegexCount = supportRegexCount;
        _typeMappingSource = typeMappingSource;
    }

    /// <inheritdoc />
    public SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if (method.DeclaringType != typeof(Regex) || !method.IsStatic)
        {
            return null;
        }

        return method.Name switch
        {
            nameof(Regex.IsMatch) when arguments.Count == 2
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                => TranslateIsMatch(arguments),
            nameof(Regex.IsMatch) when arguments.Count == 3
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                && TryGetOptions(arguments[2], out var options)
                => TranslateIsMatch(arguments, options),

            nameof(Regex.Replace) when arguments.Count == 3
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                && arguments[2].Type == typeof(string)
                => TranslateReplace(arguments),
            nameof(Regex.Replace) when arguments.Count == 4
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                && arguments[2].Type == typeof(string)
                && TryGetOptions(arguments[3], out var options)
                => TranslateReplace(arguments, options),

            nameof(Regex.Count) when _supportRegexCount
                && arguments.Count == 2
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                => TranslateCount(arguments),
            nameof(Regex.Count) when _supportRegexCount
                && arguments.Count == 3
                && arguments[0].Type == typeof(string)
                && arguments[1].Type == typeof(string)
                && TryGetOptions(arguments[2], out var options)
                => TranslateCount(arguments, options),

            _ => null
        };

        static bool TryGetOptions(SqlExpression argument, out RegexOptions options)
        {
            if (argument is SqlConstantExpression { Value: RegexOptions o } && (o & UnsupportedRegexOptions) is 0)
            {
                options = o;
                return true;
            }

            options = default;
            return false;
        }
    }

    private PgRegexMatchExpression TranslateIsMatch(IReadOnlyList<SqlExpression> arguments, RegexOptions regexOptions = RegexOptions.None)
        => _sqlExpressionFactory.RegexMatch(
            _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]),
            _sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[1]),
            regexOptions);

    private SqlExpression TranslateReplace(IReadOnlyList<SqlExpression> arguments, RegexOptions regexOptions = RegexOptions.None)
    {
        var (input, pattern, replacement) = (arguments[0], arguments[1], arguments[2]);

        List<SqlExpression> passingArguments =
        [
            _sqlExpressionFactory.ApplyDefaultTypeMapping(input),
            _sqlExpressionFactory.ApplyDefaultTypeMapping(pattern),
            _sqlExpressionFactory.ApplyDefaultTypeMapping(replacement),
            _sqlExpressionFactory.Constant(TranslateOptions(regexOptions) + "g")
        ];

        return _sqlExpressionFactory.Function(
            "regexp_replace",
            passingArguments,
            nullable: true,
            TrueArrays[passingArguments.Count],
            typeof(string),
            _typeMappingSource.FindMapping(typeof(string)));
    }

    private SqlExpression TranslateCount(IReadOnlyList<SqlExpression> arguments, RegexOptions regexOptions = RegexOptions.None)
    {
        var (input, pattern) = (arguments[0], arguments[1]);

        List<SqlExpression> passingArguments =
        [
            _sqlExpressionFactory.ApplyDefaultTypeMapping(input),
            _sqlExpressionFactory.ApplyDefaultTypeMapping(pattern)
        ];

        if (TranslateOptions(regexOptions) is { Length: not 0 } translatedOptions)
        {
            passingArguments.AddRange(
            [
                _sqlExpressionFactory.Constant(1), // The starting position has to be set to use the options in PostgreSQL
                _sqlExpressionFactory.Constant(translatedOptions)
            ]);
        }

        return _sqlExpressionFactory.Function(
            "regexp_count",
            passingArguments,
            nullable: true,
            TrueArrays[passingArguments.Count],
            typeof(int),
            _typeMappingSource.FindMapping(typeof(int)));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Rewrites a .NET replacement pattern into the syntax of PostgreSQL's <c>regexp_replace</c>: <c>$n</c> and <c>${n}</c> become
    ///     <c>\n</c>, <c>$&amp;</c> and <c>$0</c> become <c>\&amp;</c>, <c>$$</c> becomes <c>$</c>, and a backslash, which .NET copies
    ///     literally, is escaped. Whether <c>$n</c> is a substitution or literal text depends on the groups of the pattern, so
    ///     <paramref name="regex" /> must be the pattern as .NET parses it, or <see langword="null" /> if it isn't known. Returns
    ///     <see langword="null" /> when the replacement can't be rewritten: <c>$`</c>, <c>$'</c>, <c>$+</c> and <c>$_</c>, a named group
    ///     or a group above 9 have no equivalent in PostgreSQL, and without <paramref name="regex" /> a group can't be told from text.
    /// </remarks>
    public static string? TranslateReplacement(string replacement, Regex? regex)
    {
        var builder = new StringBuilder(replacement.Length);

        // This follows RegexParser.ScanDollar in .NET (without ECMAScript, which isn't translated).
        for (var i = 0; i < replacement.Length; i++)
        {
            var c = replacement[i];

            if (c == '\\')
            {
                builder.Append(@"\\");
                continue;
            }

            if (c != '$' || i + 1 == replacement.Length)
            {
                builder.Append(c);
                continue;
            }

            switch (replacement[i + 1])
            {
                case '$':
                    builder.Append('$');
                    i++;
                    continue;

                case '&':
                    builder.Append(@"\&");
                    i++;
                    continue;

                case '`' or '\'' or '+' or '_':
                    return null;
            }

            var angled = replacement[i + 1] == '{' && i + 2 < replacement.Length;
            var pos = angled ? i + 2 : i + 1;

            if (char.IsAsciiDigit(replacement[pos]))
            {
                var start = pos;
                while (pos < replacement.Length && char.IsAsciiDigit(replacement[pos]))
                {
                    pos++;
                }

                // A number too large for an int makes .NET throw
                if (regex is null
                    || !int.TryParse(replacement.AsSpan(start, pos - start), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                {
                    return null;
                }

                if ((!angled || pos < replacement.Length && replacement[pos++] == '}')
                    && Array.IndexOf(regex.GetGroupNumbers(), number) >= 0)
                {
                    switch (number)
                    {
                        case 0:
                            builder.Append(@"\&");
                            break;
                        case <= 9:
                            builder.Append('\\').Append((char)('0' + number));
                            break;
                        default:
                            return null;
                    }

                    i = pos - 1;
                    continue;
                }
            }
            else if (angled && IsWordChar(replacement[pos]))
            {
                var start = pos;
                while (pos < replacement.Length && IsWordChar(replacement[pos]))
                {
                    pos++;
                }

                if (regex is null
                    || pos < replacement.Length
                    && replacement[pos] == '}'
                    && regex.GroupNumberFromName(replacement[start..pos]) >= 0)
                {
                    return null;
                }
            }

            // Not a substitution: .NET copies the $ and goes on with the character after it
            builder.Append('$');
        }

        return builder.ToString();

        // Approximates RegexCharClass.IsBoundaryWordChar, which ends a group name
        static bool IsWordChar(char c)
            => char.IsLetterOrDigit(c) || c is '_' or '\u200C' or '\u200D';
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Parses a pattern the way .NET does, to learn its groups; returns <see langword="null" /> for a pattern .NET rejects, such as
    ///     one using PostgreSQL-only syntax.
    /// </remarks>
    public static Regex? TryParsePattern(string pattern, RegexOptions options)
    {
        try
        {
            return new Regex(pattern, options);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string TranslateOptions(RegexOptions options)
    {
        string? result;

        switch (options)
        {
            case RegexOptions.Singleline:
                return string.Empty;
            case var _ when options.HasFlag(RegexOptions.Multiline):
                result = options.HasFlag(RegexOptions.Singleline) ? "w" : "n";
                break;
            case var _ when !options.HasFlag(RegexOptions.Singleline):
                result = "p";
                break;
            default:
                result = string.Empty;
                break;
        }

        if (options.HasFlag(RegexOptions.IgnoreCase))
        {
            result += "i";
        }

        if (options.HasFlag(RegexOptions.IgnorePatternWhitespace))
        {
            result += "x";
        }

        return result;
    }
}
