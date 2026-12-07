using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Npgsql.EntityFrameworkCore.PostgreSQL.Design.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Conventions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

// Key deferrability is Npgsql-specific. Foreign key deferrability is Entity Framework Core 12 API, tested there; its PostgreSQL
// SQL is covered by NpgsqlMigrationsSqlGeneratorTest and MigrationsNpgsqlTest.
public class DeferrableConstraintTest
{
    [Fact]
    public void Fluent_api_sets_key_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });
        var model = context.GetService<IDesignTimeModel>().Model;

        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyDeferred,
            model.FindEntityType(typeof(Company)).FindKey(model.FindEntityType(typeof(Company)).FindProperty(nameof(Company.Code)))
                .GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyImmediate,
            model.FindEntityType(typeof(Badge)).FindPrimaryKey().GetDeferrability());

        // Like EF's relational annotations of this kind, deferrability is design-time only.
        var runtimeKey = context.Model.FindEntityType(typeof(Badge)).FindPrimaryKey();
        Assert.Null(runtimeKey.FindAnnotation(NpgsqlAnnotationNames.Deferrability));
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => runtimeKey.GetDeferrability()).Message);
    }

    [Fact]
    public void Convention_api_respects_configuration_source()
    {
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        var key = (IConventionKey)modelBuilder.Entity<Badge>().HasKey(b => b.Number).Metadata;

        Assert.Same(key.Builder, key.Builder.HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));
        Assert.Equal(ConfigurationSource.Convention, key.GetDeferrabilityConfigurationSource());
        Assert.Same(
            key.Builder, key.Builder.HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate, fromDataAnnotation: true));
        Assert.Equal(ConfigurationSource.DataAnnotation, key.GetDeferrabilityConfigurationSource());
        Assert.False(key.Builder.CanSetDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));
        Assert.Null(key.Builder.HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));
        Assert.Equal(ConstraintDeferrability.DeferrableInitiallyImmediate, key.GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyDeferred,
            key.SetDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred, fromDataAnnotation: true));
        Assert.Equal(ConstraintDeferrability.DeferrableInitiallyDeferred, key.GetDeferrability());
    }

    [Fact]
    public void Create_tables_with_deferrable_keys()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });

        var sql = GenerateSql(context);

        Assert.Contains("""CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY IMMEDIATE""", sql);
        Assert.Contains("""CONSTRAINT "AK_Companies_Code" UNIQUE ("Code") DEFERRABLE INITIALLY DEFERRED""", sql);
    }

    [Fact]
    public void Changing_key_deferrability_recreates_constraint()
    {
        using var source = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
            });
        using var target = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });

        var sql = GenerateSql(target, Diff(source, target));

        Assert.Contains("""ALTER TABLE "Badges" DROP CONSTRAINT "PK_Badges";""", sql);
        Assert.Contains(
            """ALTER TABLE "Badges" ADD CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY IMMEDIATE;""", sql);
        Assert.Contains("""ALTER TABLE "Companies" DROP CONSTRAINT "AK_Companies_Code";""", sql);
        Assert.Contains(
            """ALTER TABLE "Companies" ADD CONSTRAINT "AK_Companies_Code" UNIQUE ("Code") DEFERRABLE INITIALLY DEFERRED;""", sql);
    }

    [Fact]
    public void Unchanged_key_deferrability_produces_no_operations()
    {
        using var source = new DeferrableContext(
            b => b.Entity<Company>().HasAlternateKey(c => c.Code).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));
        using var target = new DeferrableContext(
            b => b.Entity<Company>().HasAlternateKey(c => c.Code).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));

        Assert.Empty(Diff(source, target));
    }

    [Fact]
    public void Hand_written_migration_operations()
    {
        var migrationBuilder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        migrationBuilder.CreateTable(
            name: "Slots",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Slots", x => x.Id)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                table.UniqueConstraint("AK_Slots_Position", x => x.Position)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
            });
        migrationBuilder.AddPrimaryKey("PK_Badges", "Badges", "Number")
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
        migrationBuilder.AddUniqueConstraint("AK_Badges_Code", "Badges", "Code")
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);

        using var context = new DeferrableContext(_ => { });

        Assert.Equal(
            """
CREATE TABLE "Slots" (
    "Id" integer NOT NULL,
    "Position" integer NOT NULL,
    CONSTRAINT "PK_Slots" PRIMARY KEY ("Id") DEFERRABLE INITIALLY IMMEDIATE,
    CONSTRAINT "AK_Slots_Position" UNIQUE ("Position") DEFERRABLE INITIALLY DEFERRED
);
ALTER TABLE "Badges" ADD CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY DEFERRED;
ALTER TABLE "Badges" ADD CONSTRAINT "AK_Badges_Code" UNIQUE ("Code") DEFERRABLE INITIALLY IMMEDIATE;

""".ReplaceLineEndings("\n"),
            JoinSql(context.GetService<IMigrationsSqlGenerator>().Generate(migrationBuilder.Operations)));
    }

    [Fact]
    public void Migration_code_round_trips_key_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
            });
        var model = context.GetService<IDesignTimeModel>().Model;
        var operations = context.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel());
        using var services = CreateDesignTimeServices(context);
        var generator = services.GetRequiredService<IMigrationsCodeGenerator>();
        var source = generator.GenerateMigration("DeferrableSnapshot", "Initial", operations, []);
        var metadata = generator.GenerateMetadata(
            "DeferrableSnapshot", typeof(DeferrableContext), "Initial", "20261201000000_Initial", model);

        CompileAndAssert(
            [source, metadata], assembly =>
            {
                var migration = (Migration)Activator.CreateInstance(assembly.GetType("DeferrableSnapshot.Initial"));
                var targetModel = context.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel, designTime: true);
                var sql = JoinSql(context.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations, targetModel));

                Assert.Equal(GenerateSql(context, operations), sql);
                Assert.Contains("""UNIQUE ("Code") DEFERRABLE INITIALLY IMMEDIATE""", sql);
                Assert.Contains("""PRIMARY KEY ("Number") DEFERRABLE INITIALLY DEFERRED""", sql);
            });
    }

    [Fact]
    public void Snapshot_round_trips_key_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });

        var source = AssertSnapshotRoundTrips(context);

        Assert.Contains(".HasDeferrability(key, ConstraintDeferrability.DeferrableInitiallyImmediate)", source);
        Assert.Contains(".HasDeferrability(key, ConstraintDeferrability.DeferrableInitiallyDeferred)", source);
        Assert.DoesNotContain(NpgsqlAnnotationNames.Deferrability, source);
    }

    [Fact]
    public void Temporal_key_round_trips_deferrability()
    {
        using var context = new DeferrableContext(
            b => b.Entity<Reservation>().ToTable("Reservations")
                .HasKey(r => new { r.Id, r.During }).WithoutOverlaps()
                .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred),
            postgresVersion: new Version(18, 0));

        Assert.Contains(
            """CONSTRAINT "PK_Reservations" PRIMARY KEY ("Id", "During" WITHOUT OVERLAPS) DEFERRABLE INITIALLY DEFERRED""",
            GenerateSql(context));
        AssertSnapshotRoundTrips(context);
    }

    [Fact]
    public void Compiled_model_does_not_have_key_deferrability()
    {
        using var context = new DeferrableContext(
            b => b.Entity<Badge>().HasKey(e => e.Number).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate));
        using var services = CreateDesignTimeServices(context);
        var options = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(DeferrableContext), ModelNamespace = "DeferrableCompiled", Language = "C#"
        };

        var files = services.GetRequiredService<ICompiledModelCodeGeneratorSelector>().Select(options)
            .GenerateModel(context.GetService<IDesignTimeModel>().Model, options);

        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.DoesNotContain(NpgsqlAnnotationNames.Deferrability, f.Code));
    }

    private static string AssertSnapshotRoundTrips(DbContext context)
    {
        var model = context.GetService<IDesignTimeModel>().Model;
        using var services = CreateDesignTimeServices(context);
        var source = services.GetRequiredService<IMigrationsCodeGenerator>()
            .GenerateSnapshot("DeferrableSnapshot", typeof(DeferrableContext), "Snapshot", model);

        CompileAndAssert(
            [source], assembly =>
            {
                var snapshot = (ModelSnapshot)Activator.CreateInstance(assembly.GetType("DeferrableSnapshot.Snapshot"));
                var snapshotModel = context.GetService<IModelRuntimeInitializer>().Initialize(snapshot.Model, designTime: true);
                Assert.Empty(
                    context.GetService<IMigrationsModelDiffer>()
                        .GetDifferences(model.GetRelationalModel(), snapshotModel.GetRelationalModel()));
            });

        return source;
    }

    private static IReadOnlyList<MigrationOperation> Diff(DbContext source, DbContext target)
        => target.GetService<IMigrationsModelDiffer>().GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

    private static string GenerateSql(DbContext context, IReadOnlyList<MigrationOperation> operations = null)
    {
        var model = context.GetService<IDesignTimeModel>().Model;
        operations ??= context.GetService<IMigrationsModelDiffer>().GetDifferences(null, model.GetRelationalModel());

        return JoinSql(context.GetService<IMigrationsSqlGenerator>().Generate(operations, model));
    }

    private static string JoinSql(IEnumerable<MigrationCommand> commands)
        => string.Concat(commands.Select(c => c.CommandText.TrimEnd().ReplaceLineEndings("\n") + "\n"));

    private static ServiceProvider CreateDesignTimeServices(DbContext context)
    {
        var services = new ServiceCollection();
        services.AddDbContextDesignTimeServices(context);
        new NpgsqlDesignTimeServices().ConfigureDesignTimeServices(services);
        services.AddEntityFrameworkDesignTimeServices();
        return services.BuildServiceProvider();
    }

    private static void CompileAndAssert(string[] sources, Action<Assembly> assert)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator)
            .Append(typeof(DeferrableConstraintTest).Assembly.Location)
            .Distinct()
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "DeferrableSnapshot",
            sources.Select(source => CSharpSyntaxTree.ParseText(source)),
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics) + Environment.NewLine + string.Join(Environment.NewLine, sources));
        stream.Position = 0;
        var loadContext = new AssemblyLoadContext("DeferrableSnapshot", isCollectible: true);
        try
        {
            assert(loadContext.LoadFromStream(stream));
        }
        finally
        {
            loadContext.Unload();
        }
    }

    public class DeferrableContext(Action<ModelBuilder> configure, Version postgresVersion = null) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql(o => o.SetPostgresVersion(postgresVersion)).EnableServiceProviderCaching(false);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Company>().ToTable("Companies");
            modelBuilder.Entity<Badge>().ToTable("Badges").HasKey(b => b.Number);
            configure(modelBuilder);
        }
    }

    public class Company
    {
        public int Id { get; set; }
        public string Code { get; set; }
    }

    public class Badge
    {
        public int Number { get; set; }
    }

    public class Reservation
    {
        public int Id { get; set; }
        public NpgsqlRange<DateTime> During { get; set; }
    }
}
