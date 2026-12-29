// ReSharper disable InconsistentNaming
namespace Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

public class NpgsqlModelValidatorTest
{
    [Fact]
    public void Throws_for_WithoutOverlaps_on_primary_key_without_range_type()
    {
        // Configure PG 18 so version check passes, but range type check fails
        var modelBuilder = CreateConventionModelBuilder(
            o => o.UseNpgsql("Host=localhost", npgsqlOptions => npgsqlOptions.SetPostgresVersion(18, 0)));

        modelBuilder.Entity<EntityWithIntPeriod>(b => b.HasKey(e => new { e.Id, e.Period }).WithoutOverlaps());

        VerifyError(
            "WITHOUT OVERLAPS on primary key in entity type 'EntityWithIntPeriod' requires the last column to be a PostgreSQL range type (e.g. daterange, tsrange, tstzrange), but property 'Period' has type 'int'.",
            modelBuilder);
    }

    [Fact]
    public void Throws_for_WithoutOverlaps_on_alternate_key_without_range_type()
    {
        // Configure PG 18 so version check passes, but range type check fails
        var modelBuilder = CreateConventionModelBuilder(
            o => o.UseNpgsql("Host=localhost", npgsqlOptions => npgsqlOptions.SetPostgresVersion(18, 0)));

        modelBuilder.Entity<EntityWithIntPeriod>(
            b =>
            {
                b.HasKey(e => e.Id);
                b.HasAlternateKey(e => new { e.Name, e.Period }).WithoutOverlaps();
            });

        VerifyError(
            "WITHOUT OVERLAPS on alternate key {'Name', 'Period'} in entity type 'EntityWithIntPeriod' requires the last column to be a PostgreSQL range type (e.g. daterange, tsrange, tstzrange), but property 'Period' has type 'int'.",
            modelBuilder);
    }

    [Fact]
    public void Throws_for_WithoutOverlaps_on_primary_key_below_postgres_18()
    {
        // Configure PG 17 to test version check
        var modelBuilder = CreateConventionModelBuilder(
            o => o.UseNpgsql("Host=localhost", npgsqlOptions => npgsqlOptions.SetPostgresVersion(17, 0)));

        modelBuilder.Entity<EntityWithIntPeriod>(b => b.HasKey(e => new { e.Id, e.Period }).WithoutOverlaps());
        VerifyError(
            "WITHOUT OVERLAPS on primary key in entity type 'EntityWithIntPeriod' requires PostgreSQL 18.0 or later.",
            modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_Period_on_foreign_key_without_without_overlaps_on_principal()
    {
        // Configure PG 18 so version check passes
        var modelBuilder = CreateConventionModelBuilder(
            o => o.UseNpgsql("Host=localhost", npgsqlOptions => npgsqlOptions.SetPostgresVersion(18, 0)));

        // Principal key does NOT have WithoutOverlaps configured
        modelBuilder.Entity<PrincipalWithIntPeriod>(
            b =>
            {
                b.HasKey(e => new { e.Id, e.Period });
            });
        modelBuilder.Entity<DependentWithIntPeriod>(
            b =>
            {
                b.HasKey(e => e.Id);
                b.HasOne<PrincipalWithIntPeriod>().WithMany()
                    .HasForeignKey(e => new { e.PrincipalId, e.Period })
                    .HasPrincipalKey(e => new { e.Id, e.Period })
                    .WithPeriod();
            });

        // The PERIOD validation should fail because principal key doesn't have WITHOUT OVERLAPS
        // Note: We would also fail the range type check, but the WITHOUT OVERLAPS check comes first
        VerifyError(
            "PERIOD on foreign key '{'PrincipalId', 'Period'}' in entity type 'DependentWithIntPeriod' requires the referenced primary key in entity type 'PrincipalWithIntPeriod' to be configured with WITHOUT OVERLAPS.",
            modelBuilder);
    }

    [ConditionalTheory]
    [InlineData(true)]
    [InlineData(false)] // Without a constraint, there's no ON UPDATE action
    public void Throws_for_Period_with_on_update_action(bool constrained)
    {
        var modelBuilder = CreateConventionModelBuilder(
            o => o.UseNpgsql("Host=localhost", npgsqlOptions => npgsqlOptions.SetPostgresVersion(18, 0)));

        modelBuilder.Entity(
            "Principal", b =>
            {
                b.Property<int>("Id");
                b.Property<NpgsqlRange<DateTime>>("Period");
                b.HasKey("Id", "Period").WithoutOverlaps();
            });
        modelBuilder.Entity(
            "Dependent", b =>
            {
                b.Property<int>("Id");
                b.Property<int>("PrincipalId");
                b.Property<NpgsqlRange<DateTime>>("Period");
                b.HasOne("Principal").WithMany()
                    .HasForeignKey("PrincipalId", "Period")
                    .WithPeriod()
                    .OnUpdate(ReferentialAction.Cascade);
                if (!constrained)
                {
                    b.ToView("Dependents");
                }
            });

        if (constrained)
        {
            VerifyError(
                "PERIOD on foreign key '{'PrincipalId', 'Period'}' in entity type 'Dependent (Dictionary<string, object>)' can't be used with the ON UPDATE action 'Cascade', since PostgreSQL only supports 'NoAction' for temporal foreign keys.",
                modelBuilder);
        }
        else
        {
            Validate(modelBuilder);
        }
    }

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_referenced_by_foreign_key()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrablePrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);

        VerifyDeferrableKeyError("primary key", "DeferrablePrincipal", "{'PrincipalId'}", "DeferrableDependent", modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_of_split_entity()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipalDetails>(
            b =>
            {
                b.ToTable("Details");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                b.SplitToTable("DetailDescriptions", t => t.Property(e => e.Description));
            });

        VerifyDeferrableKeyError("primary key", "DeferrablePrincipalDetails", "{'Id'}", "DeferrablePrincipalDetails", modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_referenced_from_tpc_derived_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<DeferrableTpcBase>().UseTpcMappingStrategy()
            .HasOne<DeferrablePrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);
        modelBuilder.Entity<DeferrableTpcDerived>();

        VerifyDeferrableKeyError("primary key", "DeferrablePrincipal", "{'PrincipalId'}", "DeferrableTpcBase", modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_referenced_from_tpt_base_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<DeferrableTptBase>().UseTptMappingStrategy();
        modelBuilder.Entity<DeferrableTptDerived>().HasOne<DeferrablePrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);

        VerifyDeferrableKeyError("primary key", "DeferrablePrincipal", "{'PrincipalId'}", "DeferrableTptDerived", modelBuilder);
    }

    [ConditionalTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Throws_for_deferrable_alternate_key_referenced_via_derived_principal(bool tpc)
    {
        var modelBuilder = CreateConventionModelBuilder();

        var baseType = tpc
            ? modelBuilder.Entity<DeferrableTptBase>().UseTpcMappingStrategy().ToTable((string)null)
            : modelBuilder.Entity<DeferrableTptBase>().UseTptMappingStrategy();
        baseType.HasAlternateKey(e => e.PrincipalId).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<DeferrableTptDerived>();
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrableTptDerived>().WithMany()
            .HasForeignKey(e => e.PrincipalId).HasPrincipalKey(e => e.PrincipalId);

        VerifyDeferrableKeyError("alternate key {'PrincipalId'}", "DeferrableTptBase", "{'PrincipalId'}", "DeferrableDependent", modelBuilder);
    }

    [ConditionalFact]
    public void Deferrable_primary_key_referenced_by_unconstrained_relationship_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrablePrincipal>().WithMany()
            .HasForeignKey(e => e.PrincipalId).IsConstrained(false);

        Validate(modelBuilder);
    }

    [ConditionalFact]
    public void Deferrable_primary_key_shared_by_table_splitting_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>(
            b =>
            {
                b.ToTable("Principals");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                b.HasOne(e => e.Details).WithOne().HasForeignKey<DeferrablePrincipalDetails>(e => e.Id);
            });
        modelBuilder.Entity<DeferrablePrincipalDetails>().ToTable("Principals");

        Validate(modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_shared_primary_keys_with_different_deferrability()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>(
            b =>
            {
                b.ToTable("Principals");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
                b.HasOne(e => e.Details).WithOne().HasForeignKey<DeferrablePrincipalDetails>(e => e.Id);
            });
        modelBuilder.Entity<DeferrablePrincipalDetails>(
            b =>
            {
                b.ToTable("Principals");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
            });

        VerifyError(
            "The keys {'Id'} on 'DeferrablePrincipalDetails' and {'Id'} on 'DeferrablePrincipal' are both mapped to 'Principals.PK_Principals', but with different deferrability ('InitiallyImmediate' and 'InitiallyDeferred').",
            modelBuilder);
    }

    private void VerifyDeferrableKeyError(
        string key,
        string principalType,
        string foreignKey,
        string dependentType,
        TestHelpers.TestModelBuilder modelBuilder)
        => VerifyError(
            $"The {key} in entity type '{principalType}' is configured as deferrable, but is referenced by the foreign key {foreignKey} in entity type '{dependentType}'. PostgreSQL requires referenced primary keys and unique constraints to be NOT DEFERRABLE.",
            modelBuilder);

    private class DeferrablePrincipal
    {
        public int Id { get; set; }
        public DeferrablePrincipalDetails Details { get; set; }
    }

    private class DeferrablePrincipalDetails
    {
        public int Id { get; set; }
        public string Description { get; set; }
    }

    private class DeferrableDependent
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    private abstract class DeferrableTpcBase
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    private class DeferrableTpcDerived : DeferrableTpcBase;

    private class DeferrableTptBase
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    private class DeferrableTptDerived : DeferrableTptBase;

    private class EntityWithIntPeriod
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Period { get; set; }
    }

    private class PrincipalWithIntPeriod
    {
        public int Id { get; set; }
        public int Period { get; set; }
    }

    private class DependentWithIntPeriod
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
        public int Period { get; set; }
    }

    protected virtual TestHelpers.TestModelBuilder CreateConventionModelBuilder(
        Func<DbContextOptionsBuilder, DbContextOptionsBuilder> configureContext = null)
        => NpgsqlTestHelpers.Instance.CreateConventionBuilder(configureContext: configureContext);

    protected virtual void VerifyError(string expectedMessage, TestHelpers.TestModelBuilder modelBuilder)
    {
        var message = Assert.Throws<InvalidOperationException>(() => Validate(modelBuilder)).Message;
        Assert.StartsWith(expectedMessage, message);
    }

    protected virtual IModel Validate(TestHelpers.TestModelBuilder modelBuilder)
        => modelBuilder.FinalizeModel();
}
