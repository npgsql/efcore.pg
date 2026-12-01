using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.EntityFrameworkCore.Migrations.Design;
using Npgsql.EntityFrameworkCore.PostgreSQL.Design.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

public class DeferrableConstraintTest
{
    [Fact]
    public void Fluent_api_sets_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Company>().HasOne(c => c.Ceo).WithOne()
                    .HasForeignKey<Company>(c => c.CeoId)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });
        var model = context.GetService<IDesignTimeModel>().Model;

        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyDeferred,
            model.FindEntityType(typeof(Employee)).GetForeignKeys().Single().GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyImmediate,
            model.FindEntityType(typeof(Company)).GetForeignKeys().Single().GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyDeferred,
            model.FindEntityType(typeof(Company)).FindKey(model.FindEntityType(typeof(Company)).FindProperty(nameof(Company.Code)))
                .GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.DeferrableInitiallyImmediate,
            model.FindEntityType(typeof(Badge)).FindPrimaryKey().GetDeferrability());
        Assert.Equal(
            ConstraintDeferrability.NotDeferrable,
            model.FindEntityType(typeof(Company)).FindPrimaryKey().GetDeferrability());

        // Like EF's relational annotations of this kind, deferrability is design-time only.
        var runtimeModel = context.Model;
        Assert.Null(
            runtimeModel.FindEntityType(typeof(Employee)).GetForeignKeys().Single()
                .FindAnnotation(NpgsqlAnnotationNames.Deferrability));
        Assert.Null(runtimeModel.FindEntityType(typeof(Badge)).FindPrimaryKey().FindAnnotation(NpgsqlAnnotationNames.Deferrability));
    }

    [Fact]
    public void Create_tables_with_deferrable_constraints()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Company>().HasOne(c => c.Ceo).WithOne()
                    .HasForeignKey<Company>(c => c.CeoId)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });

        var sql = GenerateSql(context, source: null);

        Assert.Contains(
            """CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY IMMEDIATE""", sql);
        Assert.Contains(
            """CONSTRAINT "AK_Companies_Code" UNIQUE ("Code") DEFERRABLE INITIALLY DEFERRED""", sql);
        Assert.Contains(
            """CONSTRAINT "FK_Employees_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED""",
            sql);
        Assert.Contains(
            """ALTER TABLE "Companies" ADD CONSTRAINT "FK_Companies_Employees_CeoId" FOREIGN KEY ("CeoId") REFERENCES "Employees" ("Id") DEFERRABLE INITIALLY IMMEDIATE;""",
            sql);
        Assert.Contains("""CONSTRAINT "PK_Companies" PRIMARY KEY ("Id"),""", sql);
    }

    [Theory]
    [InlineData(ConstraintDeferrability.NotDeferrable, ConstraintDeferrability.DeferrableInitiallyDeferred, " DEFERRABLE INITIALLY DEFERRED")]
    [InlineData(ConstraintDeferrability.DeferrableInitiallyDeferred, ConstraintDeferrability.DeferrableInitiallyImmediate, " DEFERRABLE INITIALLY IMMEDIATE")]
    [InlineData(ConstraintDeferrability.DeferrableInitiallyDeferred, ConstraintDeferrability.NotDeferrable, "")]
    public void Changing_foreign_key_deferrability_recreates_constraint(
        ConstraintDeferrability sourceDeferrability,
        ConstraintDeferrability targetDeferrability,
        string expectedClause)
    {
        using var source = new DeferrableContext(
            b => b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees).HasDeferrability(sourceDeferrability));
        using var target = new DeferrableContext(
            b => b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees).HasDeferrability(targetDeferrability));

        var operations = Diff(source, target);

        Assert.Collection(
            operations,
            o => Assert.Equal("FK_Employees_Companies_CompanyId", Assert.IsType<DropForeignKeyOperation>(o).Name),
            o => Assert.Equal("FK_Employees_Companies_CompanyId", Assert.IsType<AddForeignKeyOperation>(o).Name));

        Assert.Equal(
            $"""
ALTER TABLE "Employees" DROP CONSTRAINT "FK_Employees_Companies_CompanyId";
ALTER TABLE "Employees" ADD CONSTRAINT "FK_Employees_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE{expectedClause};

""".ReplaceLineEndings("\n"),
            GenerateSql(target, operations));
    }

    [Fact]
    public void Changing_key_deferrability_recreates_constraint()
    {
        using var source = new DeferrableContext(
            b =>
            {
                b.Entity<Company>().HasAlternateKey(c => c.Code);
                b.Entity<Badge>().HasKey(e => e.Number);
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
    public void Hand_written_migration_operations()
    {
        var migrationBuilder = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");
        migrationBuilder.CreateTable(
            name: "Slots",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                ParentId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Slots", x => x.Id)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                table.UniqueConstraint("AK_Slots_Position", x => x.Position)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                table.ForeignKey("FK_Slots_Slots_ParentId", x => x.ParentId, "Slots", "Id")
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
            });
        migrationBuilder.AddPrimaryKey("PK_Badges", "Badges", "Number")
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
        migrationBuilder.AddUniqueConstraint("AK_Badges_Code", "Badges", "Code")
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
        migrationBuilder.AddForeignKey("FK_Badges_Slots_SlotId", "Badges", "SlotId", "Slots", principalColumn: "Id")
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);

        using var context = new DeferrableContext(_ => { });

        Assert.Equal(
            """
CREATE TABLE "Slots" (
    "Id" integer NOT NULL,
    "Position" integer NOT NULL,
    "ParentId" integer,
    CONSTRAINT "PK_Slots" PRIMARY KEY ("Id") DEFERRABLE INITIALLY IMMEDIATE,
    CONSTRAINT "AK_Slots_Position" UNIQUE ("Position") DEFERRABLE INITIALLY DEFERRED,
    CONSTRAINT "FK_Slots_Slots_ParentId" FOREIGN KEY ("ParentId") REFERENCES "Slots" ("Id") DEFERRABLE INITIALLY DEFERRED
);
ALTER TABLE "Badges" ADD CONSTRAINT "PK_Badges" PRIMARY KEY ("Number") DEFERRABLE INITIALLY DEFERRED;
ALTER TABLE "Badges" ADD CONSTRAINT "AK_Badges_Code" UNIQUE ("Code") DEFERRABLE INITIALLY IMMEDIATE;
ALTER TABLE "Badges" ADD CONSTRAINT "FK_Badges_Slots_SlotId" FOREIGN KEY ("SlotId") REFERENCES "Slots" ("Id") DEFERRABLE INITIALLY IMMEDIATE;

""".ReplaceLineEndings("\n"),
            JoinSql(context.GetService<IMigrationsSqlGenerator>().Generate(migrationBuilder.Operations)));
    }

    [Fact]
    public void Unchanged_deferrability_produces_no_operations()
    {
        using var source = new DeferrableContext(
            b => b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));
        using var target = new DeferrableContext(
            b => b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred));

        Assert.Empty(Diff(source, target));
    }

    [Fact]
    public void Migration_code_round_trips_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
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
                Assert.Contains("""ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED""", sql);
                Assert.Contains("""UNIQUE ("Code") DEFERRABLE INITIALLY IMMEDIATE""", sql);
            });
    }

    [Fact]
    public void Snapshot_round_trips_deferrability()
    {
        using var context = new DeferrableContext(
            b =>
            {
                b.Entity<Employee>().HasOne(e => e.Company).WithMany(c => c.Employees)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Company>().HasOne(c => c.Ceo).WithOne()
                    .HasForeignKey<Company>(c => c.CeoId)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
                b.Entity<Company>().HasAlternateKey(c => c.Code)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.Entity<Badge>().HasKey(e => e.Number)
                    .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });
        var model = context.GetService<IDesignTimeModel>().Model;
        using var services = CreateDesignTimeServices(context);
        var source = services.GetRequiredService<IMigrationsCodeGenerator>()
            .GenerateSnapshot("DeferrableSnapshot", typeof(DeferrableContext), "Snapshot", model);

        Assert.Contains(".HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred)", source);
        Assert.Contains(".HasDeferrability(key, ConstraintDeferrability.DeferrableInitiallyImmediate)", source);
        Assert.DoesNotContain(NpgsqlAnnotationNames.Deferrability, source);

        CompileAndAssert(
            [source], assembly =>
            {
                var snapshot = (ModelSnapshot)Activator.CreateInstance(assembly.GetType("DeferrableSnapshot.Snapshot"));
                var snapshotModel = context.GetService<IModelRuntimeInitializer>().Initialize(snapshot.Model, designTime: true);
                Assert.Empty(
                    context.GetService<IMigrationsModelDiffer>()
                        .GetDifferences(model.GetRelationalModel(), snapshotModel.GetRelationalModel()));
            });
    }

    private static IReadOnlyList<MigrationOperation> Diff(DbContext source, DbContext target)
        => target.GetService<IMigrationsModelDiffer>().GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

    private static string GenerateSql(DbContext context, IReadOnlyList<MigrationOperation> operations = null, DbContext source = null)
    {
        var model = context.GetService<IDesignTimeModel>().Model;
        operations ??= context.GetService<IMigrationsModelDiffer>()
            .GetDifferences(source?.GetService<IDesignTimeModel>().Model.GetRelationalModel(), model.GetRelationalModel());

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

    public class DeferrableContext(Action<ModelBuilder> configure) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql().EnableServiceProviderCaching(false);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Company>().ToTable("Companies");
            modelBuilder.Entity<Company>().HasOne(c => c.Ceo).WithOne().HasForeignKey<Company>(c => c.CeoId);
            modelBuilder.Entity<Employee>().ToTable("Employees");
            modelBuilder.Entity<Badge>().ToTable("Badges").HasKey(b => b.Number);
            configure(modelBuilder);
        }
    }

    public class Company
    {
        public int Id { get; set; }
        public string Code { get; set; }
        public int? CeoId { get; set; }
        public Employee Ceo { get; set; }
        public List<Employee> Employees { get; set; } = [];
    }

    public class Employee
    {
        public int Id { get; set; }
        public int CompanyId { get; set; }
        public Company Company { get; set; }
    }

    public class Badge
    {
        public int Number { get; set; }
    }
}
