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

    private static async IAsyncEnumerable<BulkImportItem> GetItems()
    {
        yield return new BulkImportItem { Id = 42, Name = "Third", Json = """{"value":3}""", Status = BulkImportStatus.Ready };
        await Task.Yield();
        yield return new BulkImportItem { Id = 84, Name = "Fourth", Json = """{"value":4}""", Status = BulkImportStatus.Done };
    }

    private sealed class BulkImportContext(string connectionString) : DbContext
    {
        public DbSet<BulkImportItem> Items { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql(connectionString);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<BulkImportItem>(
                entity =>
                {
                    entity.Property(item => item.Id).UseIdentityAlwaysColumn();
                    entity.Property(item => item.Json).HasColumnType("jsonb");
                    entity.Property(item => item.Status).HasConversion<string>();
                });
    }

    private sealed class BulkImportItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public string Json { get; set; } = null!;
        public BulkImportStatus Status { get; set; }
    }

    private enum BulkImportStatus
    {
        Ready,
        Done
    }
}
