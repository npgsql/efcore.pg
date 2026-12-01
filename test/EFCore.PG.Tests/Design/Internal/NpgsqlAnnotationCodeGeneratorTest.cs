using Microsoft.EntityFrameworkCore.Storage.Json;
using Npgsql.EntityFrameworkCore.PostgreSQL.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Conventions;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Design.Internal;

public class NpgsqlAnnotationCodeGeneratorTest
{
    [Fact]
    public void Database_encoding_is_preserved_as_an_annotation()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseDatabaseEncoding("UTF8");

        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.GenerateFluentApiCalls((IModel)modelBuilder.Model, annotations);

        Assert.Equal("UTF8", annotations[NpgsqlAnnotationNames.DatabaseEncoding].Value);
    }

    [Theory]
    [InlineData(null, false, "numeric(9)", null)]
    [InlineData(0, false, "numeric(9,0)", "numeric(9,0)")]
    [InlineData(2, false, "numeric(9,2)", "numeric(9,2)")]
    [InlineData(null, true, "numeric", "numeric")]
    [InlineData(null, true, "numeric(9)", "numeric(9)")]
    [InlineData(null, true, "numeric(9,2)", "numeric(9,2)")]
    public void GenerateFluentApi_numeric_precision(int? scale, bool explicitlyConfigured, string storeType, string expectedStoreType)
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        var propertyBuilder = modelBuilder.Entity("Parameter").Property<decimal?>("ScalingFactor").HasPrecision(9);
        if (scale is { } s)
        {
            propertyBuilder.HasPrecision(9, s);
        }

        if (explicitlyConfigured)
        {
            propertyBuilder.HasColumnType(storeType);
        }

        var property = (IProperty)propertyBuilder.Metadata;
        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        annotations.TryAdd(RelationalAnnotationNames.ColumnType, new Annotation(RelationalAnnotationNames.ColumnType, storeType));

        var result = generator.GenerateFluentApiCalls(property, annotations)
            .SingleOrDefault(c => c.Method == nameof(RelationalPropertyBuilderExtensions.HasColumnType));

        Assert.Equal(expectedStoreType, result?.Arguments.Single());
    }

    #region Identity / sequence / HiLo

    [Fact]
    public void GenerateFluentApi_value_generation()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity(
            "Post",
            x =>
            {
                x.Property<int>("IdentityByDefault").UseIdentityByDefaultColumn();
                x.Property<int>("IdentityAlways").UseIdentityAlwaysColumn();
                x.Property<int>("Serial").UseSerialColumn();
                x.Property<int>("None").Metadata.SetValueGenerationStrategy(NpgsqlValueGenerationStrategy.None);
            });

        // Note: both serial and identity-by-default columns are considered by-convention - we don't want
        // to assume that the PostgreSQL version of the scaffolded database necessarily determines the
        // version of the database that the scaffolded model will target. This makes life difficult for
        // models with mixed strategies but that's an edge case.

        var entity = (IEntityType)modelBuilder.Model.FindEntityType("Post");

        var property = entity.GetProperties().Single(p => p.Name == "IdentityByDefault");
        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.RemoveAnnotationsHandledByConventions(property, annotations);
        Assert.Empty(annotations);
        var result = generator.GenerateFluentApiCalls(property, property.GetAnnotations().ToDictionary(a => a.Name, a => a))
            .Single();
        Assert.Equal(nameof(NpgsqlPropertyBuilderExtensions.UseIdentityByDefaultColumn), result.Method);
        Assert.Empty(result.Arguments);

        property = entity.GetProperties().Single(p => p.Name == "IdentityAlways");
        annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.RemoveAnnotationsHandledByConventions(property, annotations);
        Assert.Contains(annotations, kv => kv.Key == NpgsqlAnnotationNames.ValueGenerationStrategy);
        result = generator.GenerateFluentApiCalls(property, annotations).Single();
        Assert.Equal(nameof(NpgsqlPropertyBuilderExtensions.UseIdentityAlwaysColumn), result.Method);
        Assert.Empty(result.Arguments);

        property = entity.GetProperties().Single(p => p.Name == "Serial");
        annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.RemoveAnnotationsHandledByConventions(property, annotations);
        Assert.Empty(annotations);
        result = generator.GenerateFluentApiCalls(property, property.GetAnnotations().ToDictionary(a => a.Name, a => a))
            .Single();
        Assert.Equal(nameof(NpgsqlPropertyBuilderExtensions.UseSerialColumn), result.Method);
        Assert.Empty(result.Arguments);

        property = entity.GetProperties().Single(p => p.Name == "None");
        annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.RemoveAnnotationsHandledByConventions(property, annotations);
        Assert.Contains(annotations, kv => kv.Key == NpgsqlAnnotationNames.ValueGenerationStrategy);
        result = generator.GenerateFluentApiCalls(property, property.GetAnnotations().ToDictionary(a => a.Name, a => a))
            .Single();
        Assert.Equal(nameof(PropertyBuilder.HasAnnotation), result.Method);
        Assert.Collection(
            result.Arguments,
            a => Assert.Equal(NpgsqlAnnotationNames.ValueGenerationStrategy, a),
            a => Assert.Equal(NpgsqlValueGenerationStrategy.None, a));
    }

    [Fact]
    public void GenerateFluentApi_identity_sequence_options()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity(
            "Post",
            x =>
            {
                x.Property<int>("Id")
                    .UseIdentityByDefaultColumn()
                    .HasIdentityOptions(
                        startValue: 5,
                        incrementBy: 2,
                        minValue: 3,
                        maxValue: 2000,
                        cyclic: true,
                        numbersToCache: 10);
            });

        var property = (IProperty)modelBuilder.Model.FindEntityType("Post").GetProperties()
            .Single(p => p.Name == "Id");
        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        generator.RemoveAnnotationsHandledByConventions(property, annotations);
        Assert.Contains(annotations, kv => kv.Key == NpgsqlAnnotationNames.IdentityOptions);
        var result = generator.GenerateFluentApiCalls(property, annotations).Single();
        Assert.Equal(nameof(NpgsqlPropertyBuilderExtensions.HasIdentityOptions), result.Method);
        Assert.Equal(5L, result.Arguments[0]);
        Assert.Equal(2L, result.Arguments[1]);
        Assert.Equal(3L, result.Arguments[2]);
        Assert.Equal(2000L, result.Arguments[3]);
        Assert.Equal(true, result.Arguments[4]);
        Assert.Equal(10L, result.Arguments[5]);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IModel_works_with_IdentityByDefault()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseIdentityByDefaultColumns();

        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(((IModel)modelBuilder.Model), annotations).Single();

        Assert.Equal("UseIdentityByDefaultColumns", result.Method);
        Assert.Equal("NpgsqlModelBuilderExtensions", result.DeclaringType);

        Assert.Empty(result.Arguments);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IProperty_works_with_IdentityByDefault()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity("Post", x => x.Property<int>("Id").UseIdentityByDefaultColumn());
        var property = (IProperty)modelBuilder.Model.FindEntityType("Post").FindProperty("Id");

        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(property, annotations).Single();

        Assert.Equal("UseIdentityByDefaultColumn", result.Method);
        Assert.Equal("NpgsqlPropertyBuilderExtensions", result.DeclaringType);

        Assert.Empty(result.Arguments);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IModel_works_with_IdentityAlways()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseIdentityAlwaysColumns();

        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(((IModel)modelBuilder.Model), annotations).Single();

        Assert.Equal("UseIdentityAlwaysColumns", result.Method);
        Assert.Equal("NpgsqlModelBuilderExtensions", result.DeclaringType);

        Assert.Empty(result.Arguments);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IModel_works_with_NoIdentityGeneration()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseNoIdentityGeneration();

        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls((IModel)modelBuilder.Model, annotations).Single();

        Assert.Equal("UseNoIdentityGeneration", result.Method);
        Assert.Equal("NpgsqlModelBuilderExtensions", result.DeclaringType);

        Assert.Empty(result.Arguments);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IProperty_works_with_IdentityAlways()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity("Post", x => x.Property<int>("Id").UseIdentityAlwaysColumn());
        var property = (IProperty)modelBuilder.Model.FindEntityType("Post").FindProperty("Id");

        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(property, annotations).Single();

        Assert.Equal("UseIdentityAlwaysColumn", result.Method);
        Assert.Equal("NpgsqlPropertyBuilderExtensions", result.DeclaringType);

        Assert.Empty(result.Arguments);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IModel_works_with_HiLo()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseHiLo("HiLoIndexName", "HiLoIndexSchema");

        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls((IModel)modelBuilder.Model, annotations).Single();

        Assert.Equal("UseHiLo", result.Method);
        Assert.Equal("NpgsqlModelBuilderExtensions", result.DeclaringType);

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("HiLoIndexName", name),
            schema => Assert.Equal("HiLoIndexSchema", schema));
    }

    [ConditionalFact]
    public void GenerateFluentApi_IProperty_works_with_HiLo()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseHiLo("ModelHiLoIndexName", "ModelHiLoIndexSchema");
        modelBuilder.Entity("Post", x => x.Property<int>("Id").UseHiLo("HiLoIndexName", "HiLoIndexSchema"));
        var property = (IProperty)modelBuilder.Model.FindEntityType("Post").FindProperty("Id");

        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(property, annotations).Single();

        Assert.Equal("UseHiLo", result.Method);
        Assert.Equal("NpgsqlPropertyBuilderExtensions", result.DeclaringType);

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("HiLoIndexName", name),
            schema => Assert.Equal("HiLoIndexSchema", schema));
    }

    [ConditionalTheory]
    [InlineData(null, null)]
    [InlineData("HiLoIndexName", null)]
    [InlineData(null, "HiLoIndexSchema")]
    [InlineData("HiLoIndexName", "HiLoIndexSchema")]
    public void GenerateFluentApi_IProperty_works_with_inherited_HiLo(string name, string schema)
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.UseHiLo(name, schema);
        modelBuilder.Entity("Post", x => x.Property<int>("Id"));
        var property = modelBuilder.FinalizeModel().FindEntityType("Post").FindProperty("Id");

        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(property, annotations).Single();

        Assert.Equal("UseHiLo", result.Method);
        Assert.Equal("NpgsqlPropertyBuilderExtensions", result.DeclaringType);

        object[] expectedArguments = schema is null
            ? [name ?? NpgsqlModelExtensions.DefaultHiLoSequenceName]
            : [name ?? NpgsqlModelExtensions.DefaultHiLoSequenceName, schema];
        Assert.Equal(expectedArguments, result.Arguments);
    }

    #endregion Identity / sequence / HiLo

    #region PostgreSQL extensions

    [ConditionalFact]
    public void Extension()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.HasPostgresExtension("postgis");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresExtension));

        Assert.Collection(result.Arguments, name => Assert.Equal("postgis", name));
    }

    [ConditionalFact]
    public void Extension_with_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.HasPostgresExtension("some_schema", "postgis");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresExtension));

        Assert.Collection(
            result.Arguments,
            schema => Assert.Equal("some_schema", schema),
            name => Assert.Equal("postgis", name));
    }

    [ConditionalFact]
    public void Extension_with_null_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.HasPostgresExtension(null, "postgis");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresExtension));

        Assert.Collection(result.Arguments, name => Assert.Equal("postgis", name));
    }

    #endregion PostgreSQL extensions

    #region Enum

    [ConditionalFact]
    public void Enum()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        var enumLabels = new[] { "someValue1", "someValue2" };
        modelBuilder.HasPostgresEnum("some_enum", enumLabels);

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresEnum));

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("some_enum", name),
            labels => Assert.Equal(enumLabels, labels));
    }

    [ConditionalFact]
    public void Enum_with_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        var enumLabels = new[] { "someValue1", "someValue2" };
        modelBuilder.HasPostgresEnum("some_schema", "some_enum", enumLabels);

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresEnum));

        Assert.Collection(
            result.Arguments,
            schema => Assert.Equal("some_schema", schema),
            name => Assert.Equal("some_enum", name),
            labels => Assert.Equal(enumLabels, labels));
    }

    [ConditionalFact]
    public void Enum_with_null_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        var enumLabels = new[] { "someValue1", "someValue2" };
        modelBuilder.HasPostgresEnum(schema: null, "some_enum", enumLabels);

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresEnum));

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("some_enum", name),
            labels => Assert.Equal(enumLabels, labels));
    }

    #endregion Enum

    #region Range

    [ConditionalFact]
    public void Range()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        modelBuilder.HasPostgresRange("some_range", "some_subtype");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresRange));

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("some_range", name),
            subtype => Assert.Equal("some_subtype", subtype));
    }

    [ConditionalFact]
    public void Range_with_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        modelBuilder.HasPostgresRange("some_schema", "some_range", "some_subtype");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresRange));

        Assert.Collection(
            result.Arguments,
            schema => Assert.Equal("some_schema", schema),
            name => Assert.Equal("some_range", name),
            subtype => Assert.Equal("some_subtype", subtype),
            canonicalFunction => Assert.Null(canonicalFunction),
            subtypeOpClass => Assert.Null(subtypeOpClass),
            collation => Assert.Null(collation),
            subtypeDiff => Assert.Null(subtypeDiff));
    }

    [ConditionalFact]
    public void Range_with_null_schema()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());

        modelBuilder.HasPostgresRange(schema: null, "some_range", "some_subtype");

        var model = (IModel)modelBuilder.Model;
        var annotations = model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(model, annotations)
            .Single(c => c.Method == nameof(NpgsqlModelBuilderExtensions.HasPostgresRange));

        Assert.Collection(
            result.Arguments,
            name => Assert.Equal("some_range", name),
            subtype => Assert.Equal("some_subtype", subtype));
    }

    #endregion Range

    #region Deferrability

    [ConditionalFact]
    public void GenerateFluentApi_IForeignKey_deferrability()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity("Principal").Property<int>("Id");
        modelBuilder.Entity("Dependent", b =>
        {
            b.Property<int>("Id");
            b.Property<int>("PrincipalId");
            b.HasOne("Principal").WithMany().HasForeignKey("PrincipalId")
                .HasAnnotation(NpgsqlAnnotationNames.Deferrability, ConstraintDeferrability.DeferrableInitiallyDeferred)
                .HasAnnotation("Custom", "value");
        });

        var foreignKey = (IForeignKey)modelBuilder.Model.FindEntityType("Dependent").GetForeignKeys().Single();
        var annotations = foreignKey.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(foreignKey, annotations).Single();

        Assert.Equal("HasDeferrability", result.Method);
        Assert.Equal(ConstraintDeferrability.DeferrableInitiallyDeferred, Assert.Single(result.Arguments));
        Assert.Equal("Custom", Assert.Single(annotations).Key);
    }

    [ConditionalFact]
    public void GenerateFluentApi_IKey_deferrability()
    {
        var generator = CreateGenerator();
        var modelBuilder = new ModelBuilder(NpgsqlConventionSetBuilder.Build());
        modelBuilder.Entity("Post", b =>
        {
            b.Property<int>("Id");
            b.HasKey("Id").HasDeferrability(ConstraintDeferrability.DeferrableInitiallyImmediate)
                .HasAnnotation("Custom", "value");
        });

        var key = (IKey)modelBuilder.Model.FindEntityType("Post").FindPrimaryKey();
        var annotations = key.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = generator.GenerateFluentApiCalls(key, annotations).Single();

        Assert.Equal(nameof(NpgsqlKeyBuilderExtensions.HasDeferrability), result.Method);
        Assert.Equal(ConstraintDeferrability.DeferrableInitiallyImmediate, Assert.Single(result.Arguments));
        Assert.Equal("Custom", Assert.Single(annotations).Key);
    }

    #endregion Deferrability

    private NpgsqlAnnotationCodeGenerator CreateGenerator()
        => new(
            new AnnotationCodeGeneratorDependencies(
                new NpgsqlTypeMappingSource(
                    new TypeMappingSourceDependencies(
                        new ValueConverterSelector(new ValueConverterSelectorDependencies()),
                        new JsonValueReaderWriterSource(new JsonValueReaderWriterSourceDependencies()),
                        []
                    ),
                    new RelationalTypeMappingSourceDependencies([]),
                    new NpgsqlSqlGenerationHelper(new RelationalSqlGenerationHelperDependencies()),
                    new NpgsqlSingletonOptions())));
}
