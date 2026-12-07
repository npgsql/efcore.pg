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

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_referenced_by_foreign_key()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrablePrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);

        VerifyError(
            "The primary key in entity type 'DeferrablePrincipal' is configured as deferrable, but is referenced by the foreign key {'PrincipalId'} in entity type 'DeferrableDependent'. PostgreSQL requires referenced primary keys and unique constraints to be NOT DEFERRABLE.",
            modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_deferrable_alternate_key_referenced_by_foreign_key()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasAlternateKey(e => e.Code)
            .HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrablePrincipal>().WithMany()
            .HasForeignKey(e => e.PrincipalCode).HasPrincipalKey(e => e.Code);

        VerifyError(
            "The alternate key {'Code'} in entity type 'DeferrablePrincipal' is configured as deferrable, but is referenced by the foreign key {'PrincipalCode'} in entity type 'DeferrableDependent'. PostgreSQL requires referenced primary keys and unique constraints to be NOT DEFERRABLE.",
            modelBuilder);
    }

    [ConditionalFact]
    public void Throws_for_deferrable_primary_key_referenced_by_self_referencing_foreign_key()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrableDependent>(
            b =>
            {
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.HasOne<DeferrableDependent>().WithMany().HasForeignKey(e => e.PrincipalId);
            });

        VerifyError(
            "The primary key in entity type 'DeferrableDependent' is configured as deferrable, but is referenced by the foreign key {'PrincipalId'} in entity type 'DeferrableDependent'. PostgreSQL requires referenced primary keys and unique constraints to be NOT DEFERRABLE.",
            modelBuilder);
    }

    [ConditionalFact]
    public void Deferrable_primary_key_referenced_from_view_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
        modelBuilder.Entity<DeferrableDependent>().ToView("DependentView")
            .HasOne<DeferrablePrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);

        Validate(modelBuilder);
    }

    [ConditionalFact]
    public void Deferrable_primary_key_mapped_to_view_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DeferrablePrincipal>().ToView("PrincipalView")
            .HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
        modelBuilder.Entity<DeferrableDependent>().HasOne<DeferrablePrincipal>().WithMany()
            .HasForeignKey(e => e.PrincipalId).HasConstraintName("FK_Dependent_Principal");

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
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.HasOne(e => e.Details).WithOne().HasForeignKey<DeferrablePrincipalDetails>(e => e.Id);
            });
        modelBuilder.Entity<DeferrablePrincipalDetails>(
            b =>
            {
                b.ToTable("Principals");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
            });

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
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyDeferred);
                b.HasOne(e => e.Details).WithOne().HasForeignKey<DeferrablePrincipalDetails>(e => e.Id);
            });
        modelBuilder.Entity<DeferrablePrincipalDetails>(
            b =>
            {
                b.ToTable("Principals");
                b.HasKey(e => e.Id).HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate);
            });

        VerifyError(
            "The keys {'Id'} on 'DeferrablePrincipalDetails' and {'Id'} on 'DeferrablePrincipal' are both mapped to 'Principals.PK_Principals', but with different deferrability ('DeferrableInitiallyImmediate' and 'DeferrableInitiallyDeferred').",
            modelBuilder);
    }

    private class DeferrablePrincipal
    {
        public int Id { get; set; }
        public int Code { get; set; }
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
        public int PrincipalCode { get; set; }
    }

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
