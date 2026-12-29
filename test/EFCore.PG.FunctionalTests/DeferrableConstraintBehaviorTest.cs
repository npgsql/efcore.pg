namespace Microsoft.EntityFrameworkCore;

// Checks that PostgreSQL checks the generated constraints at the time their deferrability specifies. Most tests run in a transaction
// that is rolled back; SET CONSTRAINTS ALL IMMEDIATE checks deferred constraints like a commit would.
public class DeferrableConstraintBehaviorTest : IClassFixture<DeferrableConstraintBehaviorTest.DeferrableConstraintFixture>
{
    private DeferrableConstraintFixture Fixture { get; }

    public DeferrableConstraintBehaviorTest(DeferrableConstraintFixture fixture, ITestOutputHelper testOutputHelper)
    {
        Fixture = fixture;
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [ConditionalFact]
    public Task Initially_deferred_foreign_key_is_checked_at_the_end_of_the_transaction()
        => ExecuteWithStrategyInTransactionAsync(
            async context =>
            {
                context.DeferredChildren.Add(new DeferredChild { Id = 1, ParentId = 2 });
                await context.SaveChangesAsync();
                context.Parents.Add(new Parent { Id = 2 });
                await context.SaveChangesAsync();
                await CheckConstraintsAsync(context);

                await context.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL DEFERRED");
                context.DeferredChildren.Add(new DeferredChild { Id = 2, ParentId = 3 });
                await context.SaveChangesAsync();
                await AssertViolationAsync(PostgresErrorCodes.ForeignKeyViolation, () => CheckConstraintsAsync(context));
            });

    [ConditionalFact]
    public Task Initially_immediate_foreign_key_can_be_deferred_in_the_transaction()
        => ExecuteWithStrategyInTransactionAsync(
            async context =>
            {
                await context.Database.ExecuteSqlRawAsync("""SET CONSTRAINTS "FK_ImmediateChildren_Parents_ParentId" DEFERRED""");
                context.ImmediateChildren.Add(new ImmediateChild { Id = 1, ParentId = 2 });
                await context.SaveChangesAsync();
                context.Parents.Add(new Parent { Id = 2 });
                await context.SaveChangesAsync();
                await CheckConstraintsAsync(context);

                context.ImmediateChildren.Add(new ImmediateChild { Id = 2, ParentId = 3 });
                var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
                Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
            });

    [ConditionalFact]
    public Task Initially_deferred_alternate_key_is_checked_at_the_end_of_the_transaction()
        => ExecuteWithStrategyInTransactionAsync(
            async context =>
            {
                await context.Database.ExecuteSqlRawAsync("""INSERT INTO "Slots" ("Id", "Position") VALUES (1, 1), (2, 1)""");
                await AssertViolationAsync(PostgresErrorCodes.UniqueViolation, () => CheckConstraintsAsync(context));
            });

    [ConditionalFact]
    public Task Initially_immediate_primary_key_is_checked_at_the_end_of_each_statement()
        => ExecuteWithStrategyInTransactionAsync(
            async context =>
            {
                await context.Database.ExecuteSqlRawAsync("""INSERT INTO "Badges" ("Number") VALUES (1), (2)""");

                // A deferrable constraint is checked at the end of the statement rather than after each row, so swapping values works.
                await context.Database.ExecuteSqlRawAsync("""UPDATE "Badges" SET "Number" = 3 - "Number" """);

                await AssertViolationAsync(
                    PostgresErrorCodes.UniqueViolation,
                    () => context.Database.ExecuteSqlRawAsync("""INSERT INTO "Badges" ("Number") VALUES (1)"""));
            });

    [ConditionalTheory]
    [InlineData(1, true)]
    [InlineData(2, true)] // EF starts a transaction, so the constraint is only checked when it's committed
    [InlineData(2, false)]
    public async Task SaveChanges_wraps_violation_of_initially_deferred_foreign_key(int rows, bool async)
    {
        await using var context = CreateContext();
        context.DeferredChildren.AddRange(Enumerable.Range(1, rows).Select(i => new DeferredChild { Id = i, ParentId = 99 }));

        var exception = async
            ? await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync())
            : Assert.Throws<DbUpdateException>(() => context.SaveChanges());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        Assert.Equal(rows, exception.Entries.Count);
    }

    private static Task CheckConstraintsAsync(DeferrableConstraintContext context)
        => context.Database.ExecuteSqlRawAsync("SET CONSTRAINTS ALL IMMEDIATE");

    private static async Task AssertViolationAsync(string expectedSqlState, Func<Task> action)
        => Assert.Equal(expectedSqlState, (await Assert.ThrowsAsync<PostgresException>(action)).SqlState);

    private DeferrableConstraintContext CreateContext()
        => Fixture.CreateContext();

    private Task ExecuteWithStrategyInTransactionAsync(Func<DeferrableConstraintContext, Task> testOperation)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(CreateContext, UseTransaction, testOperation);

    private static void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    public class DeferrableConstraintContext(DbContextOptions options) : PoolableDbContext(options)
    {
        public DbSet<Parent> Parents => Set<Parent>();
        public DbSet<DeferredChild> DeferredChildren => Set<DeferredChild>();
        public DbSet<ImmediateChild> ImmediateChildren => Set<ImmediateChild>();
        public DbSet<Slot> Slots => Set<Slot>();
        public DbSet<Badge> Badges => Set<Badge>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>().Property(e => e.Id).ValueGeneratedNever();

            modelBuilder.Entity<DeferredChild>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.HasOne<Parent>().WithMany().HasForeignKey(e => e.ParentId)
                        .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                });

            modelBuilder.Entity<ImmediateChild>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.HasOne<Parent>().WithMany().HasForeignKey(e => e.ParentId)
                        .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
                });

            modelBuilder.Entity<Slot>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.HasAlternateKey(e => e.Position).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                });

            modelBuilder.Entity<Badge>(
                b =>
                {
                    b.HasKey(e => e.Number).HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
                    b.Property(e => e.Number).ValueGeneratedNever();
                });
        }
    }

    public class DeferrableConstraintFixture : SharedStoreFixtureBase<DeferrableConstraintContext>
    {
        protected override string StoreName
            => "DeferrableConstraintBehaviorTest";

        protected override ITestStoreFactory TestStoreFactory
            => NpgsqlTestStoreFactory.Instance;

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;
    }

    // ReSharper disable once MemberCanBePrivate.Global
    public class Parent
    {
        public int Id { get; set; }
    }

    // ReSharper disable once MemberCanBePrivate.Global
    public class DeferredChild
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
    }

    // ReSharper disable once MemberCanBePrivate.Global
    public class ImmediateChild
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
    }

    // ReSharper disable once MemberCanBePrivate.Global
    public class Slot
    {
        public int Id { get; set; }
        public int Position { get; set; }
    }

    // ReSharper disable once MemberCanBePrivate.Global
    public class Badge
    {
        public int Number { get; set; }
    }
}
