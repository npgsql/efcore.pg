// Licensed to the .NET Foundation under one or more agreements.
// The Npgsql team licenses this file to you under the PostgreSQL License.

namespace Microsoft.EntityFrameworkCore.Update;

[MinimumPostgresVersion(12, 0)]
public class BulkImportNpgsqlTest
{
    [ConditionalFact]
    public async Task Can_import_using_binary_copy_with_converted_and_json_values()
    {
        await using var testStore = await NpgsqlTestStore.CreateInitializedAsync($"BulkImport_{Guid.NewGuid():N}");
        await using var context = new BulkImportContext(testStore.ConnectionString);
        await context.Database.EnsureCreatedResilientlyAsync();

        context.Items.ImportFrom(
        [
            new BulkImportItem { Name = "First", Json = """{"value":1}""", Status = BulkImportStatus.Ready },
            new BulkImportItem { Name = "Second", Json = """{"value":2}""", Status = BulkImportStatus.Done }
        ]);

        var items = await context.Items.OrderBy(item => item.Id).ToListAsync();

        Assert.Equal([1, 2], items.Select(item => item.Id));
        Assert.Equal(["First", "Second"], items.Select(item => item.Name));
        Assert.Equal(["""{"value": 1}""", """{"value": 2}"""], items.Select(item => item.Json));
        Assert.Equal([BulkImportStatus.Ready, BulkImportStatus.Done], items.Select(item => item.Status));
    }

    [ConditionalFact]
    public async Task Can_import_async_stream_and_keep_identity_values_in_current_transaction()
    {
        await using var testStore = await NpgsqlTestStore.CreateInitializedAsync($"BulkImport_{Guid.NewGuid():N}");
        await using var context = new BulkImportContext(testStore.ConnectionString);
        await context.Database.EnsureCreatedResilientlyAsync();

        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Items.ImportFromAsync(
            GetItems(),
            new BulkImportOptions { KeepIdentity = true });
        await transaction.CommitAsync();

        var items = await context.Items.OrderBy(item => item.Id).ToListAsync();

        Assert.Equal([42, 84], items.Select(item => item.Id));
        Assert.Equal(["Third", "Fourth"], items.Select(item => item.Name));
    }

    [ConditionalFact]
    public async Task Can_apply_timeout_to_binary_copy()
    {
        await using var testStore = await NpgsqlTestStore.CreateInitializedAsync($"BulkImport_{Guid.NewGuid():N}");
        await using var context = new BulkImportContext(testStore.ConnectionString);
        await context.Database.EnsureCreatedResilientlyAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
CREATE FUNCTION "DelayBulkImport"() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM pg_sleep(2);
    RETURN NEW;
END;
$$
""");
        await context.Database.ExecuteSqlRawAsync(
            """
CREATE TRIGGER "DelayBulkImport"
BEFORE INSERT ON "Items"
FOR EACH ROW EXECUTE FUNCTION "DelayBulkImport"()
""");

        await Assert.ThrowsAsync<Npgsql.NpgsqlException>(
            () => context.Items.ImportFromAsync(
                [new BulkImportItem { Name = "Timed out", Json = "{}", Status = BulkImportStatus.Ready }],
                new BulkImportOptions { Timeout = 1 }));
    }

    [ConditionalFact]
    public async Task Can_import_using_multiple_binary_copy_batches()
    {
        await using var testStore = await NpgsqlTestStore.CreateInitializedAsync($"BulkImport_{Guid.NewGuid():N}");
        await using var context = new BulkImportContext(testStore.ConnectionString);
        await context.Database.EnsureCreatedResilientlyAsync();

        context.BatchCounters.Add(new BulkImportBatchCounter { Id = 1 });
        await context.SaveChangesAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
CREATE FUNCTION "CountBulkImportBatches"() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    UPDATE "BatchCounters" SET "Count" = "Count" + 1 WHERE "Id" = 1;
    RETURN NULL;
END;
$$
""");
        await context.Database.ExecuteSqlRawAsync(
            """
CREATE TRIGGER "CountBulkImportBatches"
AFTER INSERT ON "Items"
FOR EACH STATEMENT EXECUTE FUNCTION "CountBulkImportBatches"()
""");

        context.Items.ImportFrom(
            [
                new BulkImportItem { Name = "First", Json = "{}", Status = BulkImportStatus.Ready },
                new BulkImportItem { Name = "Second", Json = "{}", Status = BulkImportStatus.Done },
                new BulkImportItem { Name = "Third", Json = "{}", Status = BulkImportStatus.Ready }
            ],
            new BulkImportOptions { BatchSize = 2 });

        Assert.Equal(2, await context.BatchCounters.Select(counter => counter.Count).SingleAsync());
        Assert.Equal(3, await context.Items.CountAsync());
    }

    [ConditionalFact]
    public async Task Rolls_back_completed_batches_if_a_later_batch_fails()
    {
        await using var testStore = await NpgsqlTestStore.CreateInitializedAsync($"BulkImport_{Guid.NewGuid():N}");
        await using var context = new BulkImportContext(testStore.ConnectionString);
        await context.Database.EnsureCreatedResilientlyAsync();

        await Assert.ThrowsAsync<Npgsql.PostgresException>(
            () => context.Items.ImportFromAsync(
                [
                    new BulkImportItem { Id = 42, Name = "First", Json = "{}", Status = BulkImportStatus.Ready },
                    new BulkImportItem { Id = 42, Name = "Duplicate", Json = "{}", Status = BulkImportStatus.Done }
                ],
                new BulkImportOptions { BatchSize = 1, KeepIdentity = true }));

        Assert.Empty(await context.Items.ToListAsync());
    }

    private static async IAsyncEnumerable<BulkImportItem> GetItems()
    {
        yield return new BulkImportItem { Id = 42, Name = "Third", Json = """{"value":3}""", Status = BulkImportStatus.Ready };
        await Task.Yield();
        yield return new BulkImportItem { Id = 84, Name = "Fourth", Json = """{"value":4}""", Status = BulkImportStatus.Done };
    }

    private sealed class BulkImportContext(string connectionString) : DbContext
    {
        public DbSet<BulkImportItem> Items { get; set; }
        public DbSet<BulkImportBatchCounter> BatchCounters { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql(connectionString);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<BulkImportItem>(
                entity =>
                {
                    entity.Property(item => item.Id).UseIdentityAlwaysColumn();
                    entity.Property(item => item.Json).HasColumnType("jsonb");
                    entity.Property(item => item.Status).HasConversion<string>();
                });

            modelBuilder.Entity<BulkImportBatchCounter>(
                entity =>
                {
                    entity.Property(counter => counter.Id).ValueGeneratedNever();
                });
        }
    }

    private sealed class BulkImportItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Json { get; set; } = null!;
        public BulkImportStatus Status { get; set; }
    }

    private sealed class BulkImportBatchCounter
    {
        public int Id { get; set; }
        public int Count { get; set; }
    }

    private enum BulkImportStatus
    {
        Ready,
        Done
    }
}
