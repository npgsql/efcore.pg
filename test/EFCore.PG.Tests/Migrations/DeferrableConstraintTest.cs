using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Npgsql.EntityFrameworkCore.PostgreSQL.Design.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Conventions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

// Key deferrability is Npgsql-specific. Foreign key deferrability and ON UPDATE actions are Entity Framework Core 12 API, tested there;
// their PostgreSQL SQL is covered by NpgsqlMigrationsSqlGeneratorTest and MigrationsNpgsqlTest.
public class DeferrableConstraintTest
{
    [Fact]
    public void Key_deferrability_round_trips()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
                b.Entity<Reservation>().ToTable("Reservations")
                    .HasKey(r => new { r.Id, r.During }).WithoutOverlaps()
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
            },
            postgresVersion: new Version(18, 0));

        var sql = GenerateSql(context);
        Assert.Contains("""CONSTRAINT "AK_Companies_Code" UNIQUE ("Code") DEFERRABLE INITIALLY DEFERRED""", sql);
        Assert.Contains("""CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY IMMEDIATE""", sql);
        Assert.Contains(
            """CONSTRAINT "PK_Reservations" PRIMARY KEY ("Id", "During" WITHOUT OVERLAPS) DEFERRABLE INITIALLY DEFERRED""", sql);

        AssertMigrationRoundTrips(context);

        var snapshot = AssertSnapshotRoundTrips(context);
        Assert.Contains(".HasDeferrability(key, ConstraintDeferrability.InitiallyImmediate)", snapshot);
        Assert.DoesNotContain(NpgsqlAnnotationNames.Deferrability, snapshot);

        // Like EF's relational annotations of this kind, deferrability is design-time only.
        var runtimeKey = context.Model.FindEntityType(typeof(Badge)).FindPrimaryKey();
        Assert.Null(runtimeKey.FindAnnotation(NpgsqlAnnotationNames.Deferrability));
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => runtimeKey.GetDeferrability()).Message);
        AssertNotInCompiledModel(context, NpgsqlAnnotationNames.Deferrability);
    }

    [Fact]
    public void Convention_api_respects_configuration_source()
    {
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        var key = (IConventionKey)modelBuilder.Entity<Badge>().HasKey(b => b.Number).Metadata;

        Assert.Same(key.Builder, key.Builder.HasDeferrability(ConstraintDeferrability.InitiallyDeferred));
        Assert.Equal(ConfigurationSource.Convention, key.GetDeferrabilityConfigurationSource());
        Assert.Same(
            key.Builder, key.Builder.HasDeferrability(ConstraintDeferrability.InitiallyImmediate, fromDataAnnotation: true));
        Assert.Equal(ConfigurationSource.DataAnnotation, key.GetDeferrabilityConfigurationSource());
        Assert.False(key.Builder.CanSetDeferrability(ConstraintDeferrability.InitiallyDeferred));
        Assert.Null(key.Builder.HasDeferrability(ConstraintDeferrability.InitiallyDeferred));
        Assert.Equal(ConstraintDeferrability.InitiallyImmediate, key.GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.InitiallyDeferred,
            key.SetDeferrability(ConstraintDeferrability.InitiallyDeferred, fromDataAnnotation: true));
        Assert.Equal(ConstraintDeferrability.InitiallyDeferred, key.GetDeferrability());
    }

    [Fact]
    public void Changing_key_deferrability_recreates_constraint()
    {
        using var source = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
            });
        using var target = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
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
                    .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
                table.UniqueConstraint("AK_Slots_Position", x => x.Position)
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
            });
        migrationBuilder.AddPrimaryKey("PK_Badges", "Badges", "Number")
            .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        migrationBuilder.AddUniqueConstraint("AK_Badges_Code", "Badges", "Code")
            .HasDeferrability(ConstraintDeferrability.InitiallyImmediate);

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
    public void Checks_deferred_constraints_only_before_altering_changed_tables()
    {
        using var context = new DeferrableContext(
            b => b.Entity<Company>().HasAlternateKey(c => c.Code).HasDeferrability(ConstraintDeferrability.InitiallyDeferred));

        var migrationBuilder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        migrationBuilder.UpdateData("Companies", keyColumn: "Id", keyValue: 1, column: "Code", value: "B");
        migrationBuilder.RenameColumn("Old", "Companies", "New");
        migrationBuilder.CreateTable("Unrelated", table => new { Id = table.Column<int>(type: "integer") });
        migrationBuilder.UpdateData("Companies", keyColumn: "Id", keyValue: 2, column: "Code", value: "A");
        migrationBuilder.AddColumn<string>("Name", "Companies", type: "text", nullable: true);
        migrationBuilder.DeleteData("Companies", keyColumn: "Id", keyValue: 1);

        Assert.Equal(
            ["UPDATE", "ALTER", "CREATE", "UPDATE", "SET", "ALTER", "DELETE"],
            context.GetService<IMigrationsSqlGenerator>()
                .Generate(
                    migrationBuilder.Operations,
                    context.GetService<IDesignTimeModel>().Model,
                    // Scripts without transactions can be run in an external one
                    MigrationsSqlGenerationOptions.Script | MigrationsSqlGenerationOptions.NoTransactions)
                .Select(c => c.CommandText.Split(' ')[0]));
    }

    [Fact]
    public void On_update_action_round_trips()
    {
        using var context = new DeferrableContext(
            b => b.Entity<Dependent>().ToTable("Dependents").HasOne<Company>().WithMany()
                .HasForeignKey(e => e.CompanyCode).HasPrincipalKey(e => e.Code)
                .OnUpdate(ReferentialAction.Cascade)
                .HasDeferrability(ConstraintDeferrability.InitiallyDeferred));

        Assert.Contains(
            """
FOREIGN KEY ("CompanyCode") REFERENCES "Companies" ("Code") ON UPDATE CASCADE DEFERRABLE INITIALLY DEFERRED
""".Trim(),
            GenerateSql(context));
        AssertMigrationRoundTrips(context);
        Assert.Contains(".OnUpdate(ReferentialAction.Cascade)", AssertSnapshotRoundTrips(context));

        // Like deferrability, the action is design-time only.
        Assert.Null(
            context.Model.FindEntityType(typeof(Dependent)).GetForeignKeys().Single().FindAnnotation(NpgsqlAnnotationNames.OnUpdateAction));
        AssertNotInCompiledModel(context, NpgsqlAnnotationNames.OnUpdateAction);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("FK_Dependents_Companies", false)]
    [InlineData("FK_Dependents_Companies", true)]
    public void Foreign_keys_with_different_on_update_actions_cannot_share_a_constraint(string constraintName, bool tpc)
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Dependent>().ToTable("Dependents");
                if (tpc)
                {
                    b.Entity<Dependent>().UseTpcMappingStrategy();
                }

                b.Entity<FirstDependent>().HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyCode)
                    .HasPrincipalKey(e => e.Code).HasConstraintName(constraintName).OnUpdate(ReferentialAction.Cascade);
                b.Entity<SecondDependent>().HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyCode)
                    .HasPrincipalKey(e => e.Code).HasConstraintName(constraintName).OnUpdate(ReferentialAction.SetNull);
            });

        if (constraintName is null || tpc)
        {
            // The default names are made unique, and with TPC the constraints are on different tables
            var model = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();
            Assert.Equal(2, model.Tables.SelectMany(t => t.ForeignKeyConstraints).Count());
            return;
        }

        var exception = Assert.Throws<InvalidOperationException>(() => GenerateSql(context));
        Assert.Contains("different ON UPDATE actions", exception.Message);
    }

    [Fact]
    public void Rejects_different_deferrability_for_foreign_keys_sharing_a_constraint_to_a_split_table()
    {
        static void Configure(ModelBuilder modelBuilder, ConstraintDeferrability secondDeferrability)
        {
            modelBuilder.Entity<Company>(
                company =>
                {
                    company.Property<string>("Name");
                    company.SplitToTable("CompanyCodes", t => t.Property(e => e.Code));
                    company.HasAlternateKey(e => e.Code);
                });

            modelBuilder.Entity<Dependent>().ToTable("Dependents");
            modelBuilder.Entity<FirstDependent>().HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyCode)
                .HasPrincipalKey(e => e.Code).HasConstraintName("FK_Dependents_CompanyCodes")
                .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
            modelBuilder.Entity<SecondDependent>().HasOne<Company>().WithMany().HasForeignKey(e => e.CompanyCode)
                .HasPrincipalKey(e => e.Code).HasConstraintName("FK_Dependents_CompanyCodes")
                .HasDeferrability(secondDeferrability);
        }

        // EF's warning checks the main table, but the relational model resolves this key on the fragment.
        using var matching = new DeferrableContext(
            b => Configure(b, ConstraintDeferrability.InitiallyDeferred), ignoreUnrelatedTablesWarning: true);
        var model = matching.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        var constraint = Assert.Single(model.FindTable("Dependents", null).ForeignKeyConstraints);
        Assert.Equal("CompanyCodes", constraint.PrincipalTable.Name);
        Assert.Equal(2, constraint.MappedForeignKeys.Count());

        using var conflicting = new DeferrableContext(
            b => Configure(b, ConstraintDeferrability.InitiallyImmediate), ignoreUnrelatedTablesWarning: true);
        var exception = Assert.Throws<InvalidOperationException>(() => GenerateSql(conflicting));
        Assert.Contains("different deferrability", exception.Message);
    }

    [Fact]
    public void Scaffolded_code_configures_deferrability_and_on_update_action()
    {
        // NpgsqlDatabaseModelFactoryTest covers reading these annotations from the PostgreSQL catalog.
        var databaseModel = new DatabaseModel();
        var principals = AddTable(databaseModel, "Principals", "Id");
        var dependents = AddTable(databaseModel, "Dependents", "Id", "PrincipalId");
        var slots = AddTable(databaseModel, "Slots", "Id");
        slots.PrimaryKey![NpgsqlAnnotationNames.Deferrability] = ConstraintDeferrability.InitiallyImmediate;
        var foreignKey = new DatabaseForeignKey
        {
            Table = dependents,
            PrincipalTable = principals,
            Name = "FK_Dependents_Principals_PrincipalId",
            OnDelete = ReferentialAction.Cascade
        };
        foreignKey.Columns.Add(dependents.Columns[1]);
        foreignKey.PrincipalColumns.Add(principals.Columns[0]);
        foreignKey[NpgsqlAnnotationNames.Deferrability] = ConstraintDeferrability.InitiallyDeferred;
        foreignKey[NpgsqlAnnotationNames.OnUpdateAction] = ReferentialAction.Cascade;
        dependents.ForeignKeys.Add(foreignKey);

        using var context = new DeferrableContext(_ => { });
        using var services = CreateDesignTimeServices(context);
        var model = services.GetRequiredService<IScaffoldingModelFactory>().Create(databaseModel, new ModelReverseEngineerOptions());
        var options = new ModelCodeGenerationOptions
        {
            ContextName = "ScaffoldedContext",
            ContextNamespace = "DeferrableScaffolded",
            ModelNamespace = "DeferrableScaffolded",
            Language = "C#",
            ConnectionString = "Host=localhost",
            SuppressConnectionStringWarning = true
        };
        var scaffolded = services.GetRequiredService<IModelCodeGeneratorSelector>().Select(options).GenerateModel(model, options);

        Assert.Contains(".HasDeferrability(ConstraintDeferrability.InitiallyDeferred)", scaffolded.ContextFile.Code);
        Assert.Contains(".OnUpdate(ReferentialAction.Cascade)", scaffolded.ContextFile.Code);
        Assert.Contains(".HasDeferrability(ConstraintDeferrability.InitiallyImmediate)", scaffolded.ContextFile.Code);

        CompileAndAssert(
            [scaffolded.ContextFile.Code, .. scaffolded.AdditionalFiles.Select(f => f.Code)], assembly =>
            {
                using var scaffoldedContext = (DbContext)Activator.CreateInstance(assembly.GetType("DeferrableScaffolded.ScaffoldedContext"));
                var scaffoldedModel = scaffoldedContext.GetService<IDesignTimeModel>().Model;

                Assert.Equal(
                    ConstraintDeferrability.InitiallyImmediate,
                    scaffoldedModel.GetEntityTypes().Single(e => e.GetTableName() == "Slots").FindPrimaryKey().GetDeferrability());
                var scaffoldedForeignKey =
                    scaffoldedModel.GetEntityTypes().Single(e => e.GetTableName() == "Dependents").GetForeignKeys().Single();
                Assert.Equal(ConstraintDeferrability.InitiallyDeferred, scaffoldedForeignKey.GetDeferrability());
                Assert.Equal(ReferentialAction.Cascade, scaffoldedForeignKey.GetOnUpdateAction());
            });
    }

    private static DatabaseTable AddTable(DatabaseModel databaseModel, string name, params string[] columns)
    {
        var table = new DatabaseTable { Database = databaseModel, Name = name };
        foreach (var column in columns)
        {
            table.Columns.Add(new DatabaseColumn { Table = table, Name = column, StoreType = "integer" });
        }

        table.PrimaryKey = new DatabasePrimaryKey { Table = table, Name = "PK_" + name };
        table.PrimaryKey.Columns.Add(table.Columns[0]);
        databaseModel.Tables.Add(table);
        return table;
    }

    private static void AssertNotInCompiledModel(DbContext context, string annotationName)
    {
        using var services = CreateDesignTimeServices(context);
        var options = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(DeferrableContext), ModelNamespace = "DeferrableCompiled", Language = "C#"
        };

        var files = services.GetRequiredService<ICompiledModelCodeGeneratorSelector>().Select(options)
            .GenerateModel(context.GetService<IDesignTimeModel>().Model, options);

        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.DoesNotContain(annotationName, f.Code));
    }

    private static void AssertMigrationRoundTrips(DbContext context)
    {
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
            });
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

    public class DeferrableContext(
        Action<ModelBuilder> configure,
        Version postgresVersion = null,
        bool ignoreUnrelatedTablesWarning = false) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseNpgsql(o => o.SetPostgresVersion(postgresVersion)).EnableServiceProviderCaching(false);

            if (ignoreUnrelatedTablesWarning)
            {
                optionsBuilder.ConfigureWarnings(w => w.Ignore(RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables));
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Company>().ToTable("Companies");
            modelBuilder.Entity<Badge>(
                b =>
                {
                    b.ToTable("Badges").HasKey(e => e.Number);
                    // Shares the primary key constraint
                    b.OwnsOne(e => e.Details);
                });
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
        public BadgeDetails Details { get; set; }
    }

    public class BadgeDetails
    {
        public string Color { get; set; }
    }

    public class Dependent
    {
        public int Id { get; set; }
        public string CompanyCode { get; set; }
    }

    public class FirstDependent : Dependent;

    public class SecondDependent : Dependent;

    public class Reservation
    {
        public int Id { get; set; }
        public NpgsqlRange<DateTime> During { get; set; }
    }
}
