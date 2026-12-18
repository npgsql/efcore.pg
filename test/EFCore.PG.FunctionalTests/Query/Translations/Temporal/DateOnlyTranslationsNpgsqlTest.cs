using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;

namespace Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

public class DateOnlyTranslationsNpgsqlTest : DateOnlyTranslationsTestBase<BasicTypesQueryNpgsqlFixture>
{
    public DateOnlyTranslationsNpgsqlTest(BasicTypesQueryNpgsqlFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Year()
    {
        await base.Year();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE date_part('year', b."DateOnly")::int = 1990
""");
    }

    public override async Task Month()
    {
        await base.Month();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE date_part('month', b."DateOnly")::int = 11
""");
    }

    public override async Task Day()
    {
        await base.Day();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE date_part('day', b."DateOnly")::int = 10
""");
    }

    public override async Task DayOfYear()
    {
        await base.DayOfYear();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE date_part('doy', b."DateOnly")::int = 314
""");
    }

    public override async Task DayOfWeek()
    {
        await base.DayOfWeek();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE floor(date_part('dow', b."DateOnly"))::int = 6
""");
    }

    public override async Task DayNumber()
    {
        await base.DayNumber();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE b."DateOnly" - DATE '0001-01-01' = 726780
""");
    }

    public override async Task AddYears()
    {
        await base.AddYears();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateOnly" + INTERVAL '3 years' AS date) = DATE '1993-11-10'
""");
    }

    public override async Task AddMonths()
    {
        await base.AddMonths();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateOnly" + INTERVAL '3 months' AS date) = DATE '1991-02-10'
""");
    }

    [ConditionalTheory]
    [InlineData(-1, null)]
    [InlineData(0, 0)]
    [InlineData(1, 8)]
    public virtual async Task Add_with_nullable_argument(int id, int? amount)
    {
        await using var context = Fixture.CreateContext();
        var date = Fixture.GetExpectedData().Set<NullableBasicTypesEntity>().Single(b => b.Id == id).DateOnly;

        var result = await context.Set<NullableBasicTypesEntity>()
            .Where(b => b.Id == id)
            .Select(b => new
            {
                Years = (int?)b.DateOnly!.Value.AddYears(b.Int!.Value).Year,
                Months = (int?)b.DateOnly!.Value.AddMonths(b.Int!.Value).Month
            })
            .SingleAsync();

        Assert.Equal(amount.HasValue ? date?.AddYears(amount.Value).Year : null, result.Years);
        Assert.Equal(amount.HasValue ? date?.AddMonths(amount.Value).Month : null, result.Months);

        AssertSql(
            $"""
@id='{id}'

SELECT date_part('year', CAST(n."DateOnly" + CAST((n."Int"::text || ' years') AS interval) AS date))::int AS "Years", date_part('month', CAST(n."DateOnly" + CAST((n."Int"::text || ' months') AS interval) AS date))::int AS "Months"
FROM "NullableBasicTypesEntities" AS n
WHERE n."Id" = @id
LIMIT 2
""");
    }

    [ConditionalFact]
    public virtual async Task AddYears_and_AddMonths_in_projection()
    {
        await AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Select(b => new
            {
                b.Id,
                Years = b.DateOnly.AddYears(3),
                Months = b.DateOnly.AddMonths(3)
            }),
            elementSorter: e => e.Id,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Years, a.Years);
                Assert.Equal(e.Months, a.Months);
            });

        AssertSql(
            """
SELECT b."Id", CAST(b."DateOnly" + INTERVAL '3 years' AS date) AS "Years", CAST(b."DateOnly" + INTERVAL '3 months' AS date) AS "Months"
FROM "BasicTypesEntities" AS b
""");
    }

    [ConditionalFact]
    public virtual async Task AddMonths_with_parameter_and_AddDays_in_projection()
    {
        var months = 13;

        await AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Select(b => new
            {
                b.Id,
                Months = b.DateOnly.AddMonths(months),
                MonthsAndDays = b.DateOnly.AddMonths(1).AddDays(1)
            }),
            elementSorter: e => e.Id,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Months, a.Months);
                Assert.Equal(e.MonthsAndDays, a.MonthsAndDays);
            });

        AssertSql(
            """
@months='13'

SELECT b."Id", CAST(b."DateOnly" + CAST((@months::text || ' months') AS interval) AS date) AS "Months", CAST(b."DateOnly" + INTERVAL '1 months' AS date) + 1 AS "MonthsAndDays"
FROM "BasicTypesEntities" AS b
""");
    }

    public override async Task AddDays()
    {
        await base.AddDays();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE b."DateOnly" + 3 = DATE '1990-11-13'
""");
    }

    public override async Task DayNumber_subtraction()
    {
        await base.DayNumber_subtraction();

        AssertSql(
            """
@DayNumber='726775'

SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE (b."DateOnly" - DATE '0001-01-01') - @DayNumber = 5
""");
    }

    public override async Task FromDateTime()
    {
        await base.FromDateTime();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateTime" AT TIME ZONE 'UTC' AS date) = DATE '1998-05-04'
""");
    }

    public override async Task FromDateTime_compared_to_property()
    {
        await base.FromDateTime_compared_to_property();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateTime" AT TIME ZONE 'UTC' AS date) = b."DateOnly"
""");
    }

    public override async Task FromDateTime_compared_to_constant_and_parameter()
    {
        await base.FromDateTime_compared_to_constant_and_parameter();

        AssertSql(
            """
@dateOnly='10/11/0002' (DbType = Date)

SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateTime" AT TIME ZONE 'UTC' AS date) IN (@dateOnly, DATE '1998-05-04')
""");
    }

    public override async Task ToDateTime_property_with_constant_TimeOnly()
    {
        await base.ToDateTime_property_with_constant_TimeOnly();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE b."DateOnly" + TIME '21:05:19.9405' = TIMESTAMP '2020-01-01T21:05:19.9405'
""");
    }

    public override async Task ToDateTime_property_with_property_TimeOnly()
    {
        await base.ToDateTime_property_with_property_TimeOnly();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE b."DateOnly" + b."TimeOnly" = TIMESTAMP '2020-01-01T15:30:10'
""");
    }

    public override async Task ToDateTime_constant_DateTime_with_property_TimeOnly()
    {
        await base.ToDateTime_constant_DateTime_with_property_TimeOnly();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE DATE '1990-11-10' + b."TimeOnly" = TIMESTAMP '1990-11-10T15:30:10'
""");
    }

    public override async Task ToDateTime_with_complex_DateTime()
    {
        await base.ToDateTime_with_complex_DateTime();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE CAST(b."DateOnly" + INTERVAL '1 years' AS date) + b."TimeOnly" = TIMESTAMP '2021-01-01T15:30:10'
""");
    }

    public override async Task ToDateTime_with_complex_TimeOnly()
    {
        await base.ToDateTime_with_complex_TimeOnly();

        AssertSql(
            """
SELECT b."Id", b."Bool", b."Byte", b."ByteArray", b."DateOnly", b."DateTime", b."DateTimeOffset", b."Decimal", b."Double", b."Enum", b."FlagsEnum", b."Float", b."Guid", b."Int", b."Long", b."Short", b."String", b."TimeOnly", b."TimeSpan"
FROM "BasicTypesEntities" AS b
WHERE b."DateOnly" + b."TimeOnly" + INTERVAL '1 hours' = TIMESTAMP '2020-01-01T16:30:10'
""");
    }

    [ConditionalFact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
