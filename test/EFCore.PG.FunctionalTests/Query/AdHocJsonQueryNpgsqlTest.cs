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

    [ConditionalTheory, MemberData(nameof(IsAsyncData))] // #4185
    public virtual async Task Project_nested_json_collection_with_split_query_preserves_element_order(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<NestedCollectionsDbContext>(
            onConfiguring: options => options.ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning)),
            seed: async context =>
            {
                context.Entities.Add(
                    new NestedCollectionsEntity
                    {
                        Shapes = Enumerable.Range(0, 5)
                            .Select(
                                s => new NestedCollectionsShape
                                {
                                    Name = $"Shape{s}",
                                    Points = Enumerable.Range(0, 20).Select(p => new NestedCollectionsPoint { X = p }).ToList()
                                })
                            .ToList()
                    });
                await context.SaveChangesAsync();
            });

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.Entities
                .AsSplitQuery()
                .Select(e => e.Shapes.Select(s => new { s.Name, Points = s.Points.Select(p => p.X).ToList() }).ToList());

            var shapes = async
                ? await query.SingleAsync()
                : query.Single();

            Assert.Equal(["Shape0", "Shape1", "Shape2", "Shape3", "Shape4"], shapes.Select(s => s.Name));
            Assert.All(shapes, s => Assert.Equal(Enumerable.Range(0, 20), s.Points));

            AssertSql(
                """
SELECT e."Id"
FROM "Entities" AS e
ORDER BY e."Id" NULLS FIRST
LIMIT 2
""",
                //
                """
SELECT s1."Name", e0."Id", s1.ordinality
FROM (
    SELECT e."Id", e."Shapes"
    FROM "Entities" AS e
    ORDER BY e."Id" NULLS FIRST
    LIMIT 1
) AS e0
JOIN LATERAL ROWS FROM (jsonb_to_recordset(e0."Shapes") AS ("Name" text)) WITH ORDINALITY AS s1 ON TRUE
ORDER BY e0."Id" NULLS FIRST, s1.ordinality NULLS FIRST
""",
                //
                """
SELECT p7."X", e0."Id", s1.ordinality
FROM (
    SELECT e."Id", e."Shapes"
    FROM "Entities" AS e
    ORDER BY e."Id" NULLS FIRST
    LIMIT 1
) AS e0
JOIN LATERAL ROWS FROM (jsonb_to_recordset(e0."Shapes") AS ("Points" jsonb)) WITH ORDINALITY AS s1 ON TRUE
JOIN LATERAL ROWS FROM (jsonb_to_recordset(s1."Points") AS ("X" integer)) WITH ORDINALITY AS p7 ON TRUE
ORDER BY e0."Id" NULLS FIRST, s1.ordinality NULLS FIRST, p7.ordinality NULLS FIRST
""");
        }
    }

    protected class NestedCollectionsDbContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<NestedCollectionsEntity> Entities { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NestedCollectionsEntity>().OwnsMany(
                e => e.Shapes, b =>
                {
                    b.ToJson();
                    b.OwnsMany(s => s.Points);
                });
    }

    public class NestedCollectionsEntity
    {
        public int Id { get; set; }
        public List<NestedCollectionsShape> Shapes { get; set; }
    }

    public class NestedCollectionsShape
    {
        public string Name { get; set; }
        public List<NestedCollectionsPoint> Points { get; set; }
    }

    public class NestedCollectionsPoint
    {
        public int X { get; set; }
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

    protected void AssertSql(params string[] expected)
        => ((TestSqlLoggerFactory)ListLoggerFactory).AssertBaseline(expected);
}
