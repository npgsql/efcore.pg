using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Npgsql.EntityFrameworkCore.PostgreSQL.Design.Internal;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Scaffolding;

public class NpgsqlCompiledModelCodeGeneratorTest
{
    [Fact]
    public void NativeAot_preserves_DateTimeOffset_timestamptz_mapping()
    {
        using var context = new TimestampContext();
        var services = new ServiceCollection();
        services.AddDbContextDesignTimeServices(context);
        new NpgsqlDesignTimeServices().ConfigureDesignTimeServices(services);
        services.AddEntityFrameworkDesignTimeServices();
        using var serviceProvider = services.BuildServiceProvider();

        var options = new CompiledModelCodeGenerationOptions
        {
            ContextType = typeof(TimestampContext),
            ModelNamespace = "CompiledModels",
            Language = "C#",
            ForNativeAot = true
        };
        var generator = serviceProvider.GetRequiredService<ICompiledModelCodeGeneratorSelector>().Select(options);
        var files = generator.GenerateModel(context.GetService<IDesignTimeModel>().Model, options);
        var entity = Assert.Single(files, file => file.Path == "TimestampEntityType.cs");

        Assert.Contains("occurredAt.TypeMapping = new NpgsqlTimestampTzTypeMapping(typeof(DateTimeOffset)).Clone(", entity.Code);
        Assert.Contains("precision: 3", entity.Code);
        Assert.Contains("completedAt.TypeMapping = new NpgsqlTimestampTzTypeMapping(typeof(DateTimeOffset))", entity.Code);
        Assert.Contains("recordedAt.TypeMapping = NpgsqlTimestampTzTypeMapping.Default", entity.Code);
    }

    public class TimestampContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql("Host=localhost;Database=compiled_model");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Timestamp>().Property(t => t.OccurredAt).HasPrecision(3);
    }

    public class Timestamp
    {
        public int Id { get; set; }
        public DateTimeOffset? OccurredAt { get; set; }
        public DateTimeOffset CompletedAt { get; set; }
        public DateTime RecordedAt { get; set; }
    }
}
