#pragma warning disable EF8001 // ToJson on owned entities is obsolete

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public class AdHocJsonQueryNpgsqlTest(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "AdHocJsonQueryTests";

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => NpgsqlTestStoreFactory.Instance;

    [ConditionalTheory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Json_predicate_on_bytea(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<TypesDbContext>(
            seed: async context =>
            {
                context.Entities.AddRange(
                    new TypesContainerEntity { JsonEntity = new TypesJsonEntity { Bytea = [1, 2, 3] } },
                    new TypesContainerEntity { JsonEntity = new TypesJsonEntity { Bytea = [1, 2, 4] } });
                await context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.Entities.Where(x => x.JsonEntity.Bytea == new byte[] { 1, 2, 4 });

            var result = async
                ? await query.SingleAsync()
                : query.Single();

            Assert.Equal(2, result.Id);

            AssertSql(
                """
SELECT e."Id", e."JsonEntity"
FROM "Entities" AS e
WHERE (decode(e."JsonEntity" ->> 'Bytea', 'base64')) = BYTEA E'\\x010204'
LIMIT 2
""");
        }
    }

    [ConditionalTheory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Json_predicate_on_interval(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<TypesDbContext>(
            seed: async context =>
            {
                context.Entities.AddRange(
                    new TypesContainerEntity { JsonEntity = new TypesJsonEntity { Interval = new TimeSpan(1, 2, 3, 4, 123, 456) } },
                    new TypesContainerEntity { JsonEntity = new TypesJsonEntity { Interval = new TimeSpan(2, 2, 3, 4, 123, 456) } });
                await context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.Entities.Where(x => x.JsonEntity.Interval == new TimeSpan(2, 2, 3, 4, 123, 456));

            var result = async
                ? await query.SingleAsync()
                : query.Single();

            Assert.Equal(2, result.Id);

            AssertSql(
                """
SELECT e."Id", e."JsonEntity"
FROM "Entities" AS e
WHERE (CAST(e."JsonEntity" ->> 'Interval' AS interval)) = INTERVAL '2 02:03:04.123456'
LIMIT 2
""");
        }
    }

    protected class TypesDbContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<TypesContainerEntity> Entities { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<TypesContainerEntity>().OwnsOne(b => b.JsonEntity).ToJson();
    }

    public class TypesContainerEntity
    {
        public int Id { get; set; }
        public TypesJsonEntity JsonEntity { get; set; }
    }

    public class TypesJsonEntity
    {
        public byte[] Bytea { get; set; }
        public TimeSpan Interval { get; set; }
    }

    [ConditionalTheory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Json_collection_with_property_named_ordinality(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<OrdinalityDbContext>(
            onConfiguring: b => b.ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning)),
            seed: async context =>
            {
                context.Entities.AddRange(
                    new OrdinalityContainerEntity
                    {
                        Owned = [new() { Ordinality = 30, Name = "a" }, new() { Ordinality = 10, Name = "b" }],
                        Complex = [new() { Ordinality = 5, Other = 1 }, new() { Ordinality = 4, Other = 2 }]
                    },
                    new OrdinalityContainerEntity
                    {
                        Owned = [new() { Ordinality = 1, Name = "c" }], Complex = [new() { Ordinality = 7, Other = 3 }]
                    });
                await context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // Predicate
        var predicateQuery = context.Entities.Where(x => x.Owned.Any(o => o.Ordinality == 10)).Select(x => x.Id);
        Assert.Equal([1], async ? await predicateQuery.ToListAsync() : predicateQuery.ToList());

        // Projecting the elements uses the ordinality column to identify and order them
        var projectionQuery = context.Entities.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Owned.Where(o => o.Ordinality > 1).ToList());
        var owned = async ? await projectionQuery.ToListAsync() : projectionQuery.ToList();
        Assert.Equal([30, 10], owned[0].Select(o => o.Ordinality));
        Assert.Equal(["a", "b"], owned[0].Select(o => o.Name));
        Assert.Empty(owned[1]);

        // Ordering by the property, not by the position in the array
        var orderingQuery = context.Entities.OrderBy(x => x.Id).Select(x => x.Owned.OrderBy(o => o.Ordinality).First().Name);
        Assert.Equal(["b", "c"], async ? await orderingQuery.ToListAsync() : orderingQuery.ToList());

        // Another property is called ordinality0
        var complexQuery = context.Entities.Where(x => x.Complex.Any(o => o.Ordinality == 4 && o.Other == 2)).Select(x => x.Id);
        Assert.Equal([1], async ? await complexQuery.ToListAsync() : complexQuery.ToList());

        AssertSql(
            """
SELECT e."Id"
FROM "Entities" AS e
WHERE EXISTS (
    SELECT 1
    FROM ROWS FROM (jsonb_to_recordset(e."Owned") AS (ordinality integer)) WITH ORDINALITY AS o(ordinality, ordinality0)
    WHERE o.ordinality = 10)
""",
            //
            """
SELECT e."Id", o0."Id", o0."Name", o0.ordinality, o0.ordinality0
FROM "Entities" AS e
LEFT JOIN LATERAL (
    SELECT e."Id", o."Name", o.ordinality, o.ordinality0
    FROM ROWS FROM (jsonb_to_recordset(e."Owned") AS (
        "Name" text,
        ordinality integer
    )) WITH ORDINALITY AS o("Name", ordinality, ordinality0)
    WHERE o.ordinality > 1
) AS o0 ON TRUE
ORDER BY e."Id" NULLS FIRST
""",
            //
            """
SELECT (
    SELECT o."Name"
    FROM ROWS FROM (jsonb_to_recordset(e."Owned") AS (
        "Name" text,
        ordinality integer
    )) WITH ORDINALITY AS o("Name", ordinality, ordinality0)
    ORDER BY o.ordinality NULLS FIRST
    LIMIT 1)
FROM "Entities" AS e
ORDER BY e."Id" NULLS FIRST
""",
            //
            """
SELECT e."Id"
FROM "Entities" AS e
WHERE EXISTS (
    SELECT 1
    FROM ROWS FROM (jsonb_to_recordset(e."Complex") AS (
        ordinality integer,
        ordinality0 integer
    )) WITH ORDINALITY AS c(ordinality, ordinality0, ordinality1)
    WHERE c.ordinality = 4 AND c.ordinality0 = 2)
""");
    }

    protected class OrdinalityDbContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<OrdinalityContainerEntity> Entities { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<OrdinalityContainerEntity>(
                b =>
                {
                    b.OwnsMany(
                        x => x.Owned, o =>
                        {
                            o.ToJson();
                            o.Property(x => x.Ordinality).HasJsonPropertyName("ordinality");
                        });
                    b.ComplexCollection(
                        x => x.Complex, c =>
                        {
                            c.ToJson();
                            c.Property(x => x.Ordinality).HasJsonPropertyName("ordinality");
                            c.Property(x => x.Other).HasJsonPropertyName("ordinality0");
                        });
                });
    }

    public class OrdinalityContainerEntity
    {
        public int Id { get; set; }
        public List<OrdinalityOwnedEntity> Owned { get; set; }
        public List<OrdinalityComplexType> Complex { get; set; }
    }

    public class OrdinalityOwnedEntity
    {
        public int Ordinality { get; set; }
        public string Name { get; set; }
    }

    public class OrdinalityComplexType
    {
        public int Ordinality { get; set; }
        public int Other { get; set; }
    }

    protected void AssertSql(params string[] expected)
        => ((TestSqlLoggerFactory)ListLoggerFactory).AssertBaseline(expected);
}
