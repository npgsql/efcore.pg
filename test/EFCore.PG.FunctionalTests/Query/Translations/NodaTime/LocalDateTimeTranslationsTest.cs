using Microsoft.EntityFrameworkCore.TestModels.NodaTime;
using NodaTime;

namespace Microsoft.EntityFrameworkCore.Query.Translations.NodaTime;

public class LocalDateTimeTranslationsTest : QueryTestBase<NodaTimeQueryNpgsqlFixture>
{
    public LocalDateTimeTranslationsTest(NodaTimeQueryNpgsqlFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Subtract_LocalDateTime(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime + Period.FromDays(1) - t.LocalDateTime == Period.FromDays(1)));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE (n."LocalDateTime" + INTERVAL 'P1D') - n."LocalDateTime" = INTERVAL 'P1D'
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Year(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Year == 2018));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE trunc(date_part('year', n."LocalDateTime") - 0.5)::int + 1 = 2018
""");
    }

    [ConditionalTheory]
    [InlineData(false, -100)]
    [InlineData(true, -100)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public async Task Year_astronomical(bool async, int year)
    {
        await using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();

                var entity = await context.NodaTimeTypes.SingleAsync();
                entity.LocalDateTime = new LocalDateTime(year, 12, 31, 12, 0);
                await context.SaveChangesAsync();
                Fixture.TestSqlLoggerFactory.Clear();

                var query = context.NodaTimeTypes.Select(t => t.LocalDateTime.Year);
                Assert.Equal(year, async ? await query.SingleAsync() : query.Single());

                AssertSql(
                    """
SELECT trunc(date_part('year', n."LocalDateTime") - 0.5)::int + 1
FROM "NodaTimeTypes" AS n
LIMIT 2
""");
            });
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Month(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Month == 4));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE date_part('month', n."LocalDateTime")::int = 4
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task DayOfYear(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.DayOfYear == 110));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE date_part('doy', n."LocalDateTime")::int = 110
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Day(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Day == 20));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE date_part('day', n."LocalDateTime")::int = 20
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Hour(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Hour == 10));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE date_part('hour', n."LocalDateTime")::int = 10
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Minute(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Minute == 31));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE date_part('minute', n."LocalDateTime")::int = 31
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Second(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Second == 33));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE floor(date_part('second', n."LocalDateTime"))::int = 33
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Date(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.Date == new LocalDate(2018, 4, 20)));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE n."LocalDateTime"::date = DATE '2018-04-20'
""");
    }

    [ConditionalFact] // #3831
    public async Task DateTrunc()
    {
        await using var ctx = CreateContext();

        _ = await ctx.Set<NodaTimeTypes>().Select(t => EF.Functions.DateTrunc("day", t.LocalDateTime)).ToListAsync();

        AssertSql(
            """
SELECT date_trunc('day', n."LocalDateTime")
FROM "NodaTimeTypes" AS n
""");
    }

    [ConditionalFact] // #3831
    public Task DateTrunc_with_timezone_is_not_translated()
    {
        using var ctx = CreateContext();

        return AssertTranslationFailed(
            () => ctx.Set<NodaTimeTypes>()
                .Where(t => EF.Functions.DateTrunc("day", t.LocalDateTime, "Europe/Berlin") == default)
                .ToListAsync());
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task Time(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.TimeOfDay == new LocalTime(10, 31, 33, 666)));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE n."LocalDateTime"::time = TIME '10:31:33.666'
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task DayOfWeek(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(t => t.LocalDateTime.DayOfWeek == IsoDayOfWeek.Friday));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE CASE floor(date_part('dow', n."LocalDateTime"))::int
    WHEN 0 THEN 7
    ELSE floor(date_part('dow', n."LocalDateTime"))::int
END = 5
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task InZoneLeniently_ToInstant(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(
                t => t.LocalDateTime.InZoneLeniently(DateTimeZoneProviders.Tzdb["Europe/Berlin"]).ToInstant()
                    == new ZonedDateTime(new LocalDateTime(2018, 4, 20, 8, 31, 33, 666), DateTimeZone.Utc, Offset.Zero).ToInstant()));

        AssertSql(
            """
@ToInstant='2018-04-20T08:31:33Z' (DbType = DateTime)

SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE n."LocalDateTime" AT TIME ZONE 'Europe/Berlin' = @ToInstant
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task InZoneLeniently_ToInstant_with_column_time_zone(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>().Where(
                t => t.LocalDateTime.InZoneLeniently(DateTimeZoneProviders.Tzdb[t.TimeZoneId]).ToInstant()
                    == new ZonedDateTime(
                        new LocalDateTime(2018, 4, 20, 8, 31, 33, 666), DateTimeZone.Utc, Offset.Zero).ToInstant()));

        AssertSql(
            """
@ToInstant='2018-04-20T08:31:33Z' (DbType = DateTime)

SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE n."LocalDateTime" AT TIME ZONE n."TimeZoneId" = @ToInstant
""");
    }

    public static IEnumerable<object[]> InZoneLenientlyLocalMembersData()
    {
        foreach (var async in new[] { false, true })
        foreach (var timeZoneSource in new[] { "constant", "parameter", "column" })
        foreach (var sessionTimeZone in new[] { "Etc/UTC", "America/New_York" })
        foreach (var member in new[] { "Hour", "Date", "LocalDateTime" })
        foreach (var localDateTime in new[]
                 {
                     new LocalDateTime(2026, 6, 15, 0, 30),
                     new LocalDateTime(2026, 3, 29, 2, 30),
                     new LocalDateTime(2026, 10, 25, 2, 30)
                 })
        {
            yield return [async, timeZoneSource, sessionTimeZone, localDateTime, member];
        }
    }

    [ConditionalTheory]
    [MemberData(nameof(InZoneLenientlyLocalMembersData))]
    public async Task InZoneLeniently_local_members(
        bool async, string timeZoneSource, string sessionTimeZone, LocalDateTime localDateTime, string member)
    {
        await using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();
                await context.Database.ExecuteSqlAsync($"SELECT set_config('TimeZone', {sessionTimeZone}, true)");

                var entity = await context.NodaTimeTypes.SingleAsync();
                Assert.Equal("Europe/Berlin", entity.TimeZoneId);
                entity.LocalDateTime = localDateTime;
                await context.SaveChangesAsync();
                Fixture.TestSqlLoggerFactory.Clear();

                var timeZone = DateTimeZoneProviders.Tzdb["Europe/Berlin"];
                IQueryable<ZonedDateTime> query = timeZoneSource switch
                {
                    "constant" => context.NodaTimeTypes.Select(
                        t => t.LocalDateTime.InZoneLeniently(DateTimeZoneProviders.Tzdb["Europe/Berlin"])),
                    "parameter" => context.NodaTimeTypes.Select(t => t.LocalDateTime.InZoneLeniently(timeZone)),
                    "column" => context.NodaTimeTypes.Select(
                        t => t.LocalDateTime.InZoneLeniently(DateTimeZoneProviders.Tzdb[t.TimeZoneId])),
                    _ => throw new UnreachableException()
                };

                // Project only the member under test so a LocalDateTime read failure cannot mask Hour or Date results.
                object result = member switch
                {
                    "Hour" => async ? await query.Select(t => t.Hour).SingleAsync() : query.Select(t => t.Hour).Single(),
                    "Date" => async ? await query.Select(t => t.Date).SingleAsync() : query.Select(t => t.Date).Single(),
                    "LocalDateTime" => async
                        ? await query.Select(t => t.LocalDateTime).SingleAsync()
                        : query.Select(t => t.LocalDateTime).Single(),
                    _ => throw new UnreachableException()
                };
                var expected = localDateTime.InZoneLeniently(timeZone);
                Assert.Equal(member switch
                {
                    "Hour" => (object)expected.Hour,
                    "Date" => expected.Date,
                    "LocalDateTime" => expected.LocalDateTime,
                    _ => throw new UnreachableException()
                }, result);

                var zoneSql = timeZoneSource switch
                {
                    "constant" => "'Europe/Berlin'",
                    "parameter" => "@timeZone",
                    "column" => "n.\"TimeZoneId\"",
                    _ => throw new UnreachableException()
                };
                var parameterSql = timeZoneSource == "parameter" ? "@timeZone='Europe/Berlin'\n\n" : "";
                var localSql = $"(n.\"LocalDateTime\" AT TIME ZONE {zoneSql}) AT TIME ZONE {zoneSql}";
                var memberSql = member switch
                {
                    "Hour" => $"date_part('hour', {localSql})::int",
                    "Date" => $"CAST({localSql} AS date)",
                    "LocalDateTime" => localSql,
                    _ => throw new UnreachableException()
                };
                AssertSql(
                    parameterSql + $"""
SELECT {memberSql}
FROM "NodaTimeTypes" AS n
LIMIT 2
""");
            });
    }

    [ConditionalFact]
    public async Task Distance()
    {
        await using var context = CreateContext();
        var closest = await context.NodaTimeTypes
            .OrderBy(t => EF.Functions.Distance(t.LocalDateTime, new LocalDateTime(2018, 4, 1, 0, 0, 0))).FirstAsync();

        Assert.Equal(1, closest.Id);

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
ORDER BY n."LocalDateTime" <-> TIMESTAMP '2018-04-01T00:00:00' NULLS FIRST
LIMIT 1
""");
    }

    [ConditionalTheory]
    [MemberData(nameof(IsAsyncData))]
    public async Task ToDateTimeUnspecified(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<NodaTimeTypes>()
                .Where(t => t.LocalDateTime.ToDateTimeUnspecified() == new DateTime(2018, 4, 20, 10, 31, 33, 666)));

        AssertSql(
            """
SELECT n."Id", n."DateInterval", n."Duration", n."Instant", n."InstantRange", n."Interval", n."LocalDate", n."LocalDate2", n."LocalDateRange", n."LocalDateTime", n."LocalTime", n."Long", n."OffsetTime", n."Period", n."TimeZoneId", n."ZonedDateTime"
FROM "NodaTimeTypes" AS n
WHERE n."LocalDateTime" = TIMESTAMP '2018-04-20T10:31:33.666'
""");
    }

    private NodaTimeContext CreateContext()
        => Fixture.CreateContext();

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
