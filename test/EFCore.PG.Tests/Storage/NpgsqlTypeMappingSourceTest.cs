using System.Net;
using System.Net.NetworkInformation;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;
using NetTopologySuite.Geometries;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Npgsql.EntityFrameworkCore.PostgreSQL.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal;
using Npgsql.EntityFrameworkCore.PostgreSQL.Storage.Internal.Mapping;

namespace Npgsql.EntityFrameworkCore.PostgreSQL.Storage;

public class NpgsqlTypeMappingSourceTest
{
    [Theory]
    [InlineData("integer", typeof(int), null, null, null, false)]
    [InlineData("integer[]", typeof(List<int>), null, null, null, false)]
    [InlineData("int", typeof(int), null, null, null, false)]
    [InlineData("int[]", typeof(List<int>), null, null, null, false)]
    [InlineData("numeric", typeof(decimal), null, null, null, false)]
    [InlineData("numeric(10,2)", typeof(decimal), null, 10, 2, false)]
    [InlineData("text", typeof(string), null, null, null, false)]
    [InlineData("TEXT", typeof(string), null, null, null, false)]
    [InlineData("character(8)", typeof(string), 8, null, null, true)]
    [InlineData("char(8)", typeof(string), 8, null, null, true)]
    [InlineData("character(1)", typeof(char), 1, null, null, true)]
    [InlineData("char(1)", typeof(char), 1, null, null, true)]
    [InlineData("character", typeof(char), null, null, null, true)]
    [InlineData("character varying(8)", typeof(string), 8, null, null, false)]
    [InlineData("varchar(8)", typeof(string), 8, null, null, false)]
    [InlineData("varchar", typeof(string), null, null, null, false)]
    [InlineData("timestamp with time zone", typeof(DateTime), null, null, null, false)]
    [InlineData("timestamp without time zone", typeof(DateTime), null, null, null, false)]
    [InlineData("date", typeof(DateOnly), null, null, null, false)]
    [InlineData("time", typeof(TimeOnly), null, null, null, false)]
    [InlineData("time without time zone", typeof(TimeOnly), null, null, null, false)]
    [InlineData("interval", typeof(TimeSpan), null, null, null, false)]
    [InlineData("dummy", typeof(DummyType), null, null, null, false)]
    [InlineData("int4range", typeof(NpgsqlRange<int>), null, null, null, false)]
    [InlineData("floatrange", typeof(NpgsqlRange<float>), null, null, null, false)]
    [InlineData("dummyrange", typeof(NpgsqlRange<DummyType>), null, null, null, false)]
    [InlineData("int4multirange", typeof(List<NpgsqlRange<int>>), null, null, null, false)]
    [InlineData("geometry", typeof(Geometry), null, null, null, false)]
    [InlineData("geometry(Polygon)", typeof(Polygon), null, null, null, false)]
    [InlineData("geography(Point, 4326)", typeof(Point), null, null, null, false)]
    [InlineData("geometry(pointz, 4326)", typeof(Point), null, null, null, false)]
    [InlineData("geography(LineStringZM)", typeof(LineString), null, null, null, false)]
    [InlineData("geometry(POLYGONM)", typeof(Polygon), null, null, null, false)]
    [InlineData("xid", typeof(uint), null, null, null, false)]
    [InlineData("xid8", typeof(ulong), null, null, null, false)]
    [InlineData("jsonpath", typeof(string), null, null, null, false)]
    [InlineData("cidr", typeof(IPNetwork), null, null, null, false)]
    public void By_StoreType(string typeName, Type type, int? size, int? precision, int? scale, bool fixedLength)
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeName);

        Assert.NotNull(mapping);
        Assert.Same(type, mapping.ClrType);
        Assert.Equal(size, mapping.Size);
        Assert.Equal(precision, mapping.Precision);
        Assert.Equal(scale, mapping.Scale);
        Assert.False(mapping.IsUnicode);
        Assert.Equal(fixedLength, mapping.IsFixedLength);
        Assert.Equal(typeName, mapping.StoreType);
    }

    [Fact]
    public void Varchar32()
    {
        var mapping = CreateTypeMappingSource().FindMapping("varchar(32)");
        Assert.Same(typeof(string), mapping.ClrType);
        Assert.Equal("varchar(32)", mapping.StoreType);
        Assert.Equal(32, mapping.Size);
    }

    [Fact]
    public void Varchar32_Array()
    {
        var mapping = CreateTypeMappingSource().FindMapping("varchar(32)[]");

        var arrayMapping = Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(mapping);
        Assert.Same(typeof(List<string>), arrayMapping.ClrType);
        Assert.Equal("varchar(32)[]", arrayMapping.StoreType);
        Assert.Null(arrayMapping.Size);

        var elementMapping = arrayMapping.ElementTypeMapping;
        Assert.Same(typeof(string), elementMapping.ClrType);
        Assert.Equal("varchar(32)", elementMapping.StoreType);
        Assert.Equal(32, elementMapping.Size);
    }

    [Fact]
    public void Timestamp_without_time_zone_5()
    {
        var mapping = CreateTypeMappingSource().FindMapping("timestamp(5) without time zone");
        Assert.Same(typeof(DateTime), mapping.ClrType);
        Assert.Equal("timestamp(5) without time zone", mapping.StoreType);
        // Precision/Scale not actually exposed on RelationalTypeMapping...
    }

    [Fact]
    public void Timestamp_without_time_zone_Array_5()
    {
        var arrayMapping =
            Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(CreateTypeMappingSource().FindMapping("timestamp(5) without time zone[]"));
        Assert.Same(typeof(List<DateTime>), arrayMapping.ClrType);
        Assert.Equal("timestamp(5) without time zone[]", arrayMapping.StoreType);

        var elementMapping = arrayMapping.ElementTypeMapping;
        Assert.Same(typeof(DateTime), elementMapping.ClrType);
        Assert.Equal("timestamp(5) without time zone", elementMapping.StoreType);
    }

    [Theory]
    [InlineData(typeof(int), "integer")]
    [InlineData(typeof(int[]), "integer[]")]
    [InlineData(typeof(byte[]), "bytea")]
    [InlineData(typeof(DateTime), "timestamp with time zone")]
    [InlineData(typeof(DateOnly), "date")]
    [InlineData(typeof(TimeOnly), "time without time zone")]
    [InlineData(typeof(TimeSpan), "interval")]
    [InlineData(typeof(DummyType), "dummy")]
    [InlineData(typeof(NpgsqlRange<int>), "int4range")]
    [InlineData(typeof(NpgsqlRange<float>), "floatrange")]
    [InlineData(typeof(NpgsqlRange<DummyType>), "dummyrange")]
    [InlineData(typeof(NpgsqlRange<int>[]), "int4multirange")]
    [InlineData(typeof(List<NpgsqlRange<int>>), "int4multirange")]
    [InlineData(typeof(Geometry), "geometry")]
    [InlineData(typeof(Point), "geometry")]
    [InlineData(typeof(IPAddress), "inet")]
    [InlineData(typeof(IPNetwork), "cidr")]
#pragma warning disable CS0618 // NpgsqlCidr is obsolete, replaced by .NET IPNetwork
    [InlineData(typeof(NpgsqlCidr), "cidr")] // legacy
#pragma warning restore CS0618
    [InlineData(typeof(PhysicalAddress), "macaddr")]
    public void By_ClrType(Type clrType, string expectedStoreType)
    {
        var mapping = CreateTypeMappingSource().FindMapping(clrType);
        Assert.Equal(expectedStoreType, mapping.StoreType);
        Assert.Same(clrType, mapping.ClrType);
    }

    [Theory]
    [InlineData(typeof(NpgsqlTsQuery))]
    [InlineData(typeof(NpgsqlTsQueryLexeme))]
    [InlineData(typeof(NpgsqlTsQueryNot))]
    [InlineData(typeof(NpgsqlTsQueryBinOp))]
    [InlineData(typeof(NpgsqlTsQueryAnd))]
    [InlineData(typeof(NpgsqlTsQueryOr))]
    [InlineData(typeof(NpgsqlTsQueryFollowedBy))]
    [InlineData(typeof(NpgsqlTsQueryEmpty))]
    public void TsQuery(Type clrType)
    {
        var mapping = Assert.IsType<NpgsqlTsQueryTypeMapping>(CreateTypeMappingSource().FindMapping(clrType));
        Assert.Equal("tsquery", mapping.StoreType);
        Assert.Same(typeof(NpgsqlTsQuery), mapping.ClrType);
    }

    [Theory]
    [InlineData(typeof(decimal), "numeric(5)")]
    [InlineData(typeof(DateTime), "timestamp(5) with time zone")]
    [InlineData(typeof(TimeSpan), "interval(5)")]
    [InlineData(typeof(int), "integer")]
    public void By_ClrType_and_precision(Type clrType, string expectedStoreType)
    {
        var mapping = CreateTypeMappingSource().FindMapping(clrType, null, precision: 5);
        Assert.Equal(expectedStoreType, mapping.StoreType);
        Assert.Same(clrType, mapping.ClrType);
    }

    [Theory]
    [InlineData(typeof(decimal[]), "numeric(5)[]")]
    [InlineData(typeof(DateTime[]), "timestamp(5) with time zone[]")]
    [InlineData(typeof(TimeSpan[]), "interval(5)[]")]
    [InlineData(typeof(int[]), "integer[]")]
    public void By_ClrType_and_element_precision(Type clrType, string expectedStoreType)
    {
        var model = CreateEmptyModel();
        var arrayMapping = CreateTypeMappingSource().FindMapping(
            clrType, model,
            CreateTypeMappingSource().FindMapping(clrType.GetElementType()!, null, precision: 5)!);

        Assert.Equal(expectedStoreType, arrayMapping.StoreType);
        Assert.Same(clrType, arrayMapping.ClrType);
        Assert.Null(arrayMapping.Precision);

        var elementMapping = Assert.IsAssignableFrom<RelationalTypeMapping>(arrayMapping.ElementTypeMapping);
        Assert.Equal(5, elementMapping.Precision);
        Assert.Equal(expectedStoreType[..^2], elementMapping.StoreType);
        Assert.Same(clrType.GetElementType(), elementMapping.ClrType);
    }

    [Theory]
    [InlineData("integer", typeof(int))]
    [InlineData("numeric", typeof(float))]
    [InlineData("numeric", typeof(double))]
    [InlineData("date", typeof(DateOnly))]
    [InlineData("date", typeof(DateTime))]
    [InlineData("time", typeof(TimeOnly))]
    [InlineData("time", typeof(TimeSpan))]
    [InlineData("integer[]", typeof(int[]))]
    [InlineData("integer[]", typeof(List<int>))]
    [InlineData("smallint[]", typeof(byte[]))]
    [InlineData("dummy", typeof(DummyType))]
    [InlineData("int4range", typeof(NpgsqlRange<int>))]
    [InlineData("floatrange", typeof(NpgsqlRange<float>))]
    [InlineData("dummyrange", typeof(NpgsqlRange<DummyType>))]
    [InlineData("geometry", typeof(Geometry))]
    [InlineData("geometry(Point, 4326)", typeof(Geometry))]
    [InlineData("xid", typeof(uint))]
    [InlineData("xid8", typeof(ulong))]
    public void By_StoreType_with_ClrType(string storeType, Type clrType)
    {
        var mapping = CreateTypeMappingSource().FindMapping(clrType, storeType);
        Assert.Equal(storeType, mapping.StoreType);
        Assert.Same(clrType, mapping.ClrType);
    }

    [Theory]
    [InlineData("integer", typeof(UnknownType))]
    //[InlineData("integer[]", typeof(UnknownType))] TODO Implement
    [InlineData("dummy", typeof(UnknownType))]
    [InlineData("int4range", typeof(UnknownType))]
    [InlineData("floatrange", typeof(UnknownType))]
    [InlineData("dummyrange", typeof(UnknownType))]
    [InlineData("geometry", typeof(UnknownType))]
    public void By_StoreType_with_wrong_ClrType(string storeType, Type wrongClrType)
        => Assert.Null(CreateTypeMappingSource().FindMapping(wrongClrType, storeType));

    // Happens when using domain/aliases: we don't know about the domain but continue with the mapping based on the ClrType
    [Fact]
    public void Unknown_StoreType_with_known_ClrType()
        => Assert.Equal("some_domain", CreateTypeMappingSource().FindMapping(typeof(int), "some_domain").StoreType);

    [Fact]
    public void Varchar_mapping_sets_NpgsqlDbType()
    {
        var mapping = CreateTypeMappingSource().FindMapping("character varying");
        var parameter = (NpgsqlParameter)mapping.CreateParameter(new NpgsqlCommand(), "p", "foo");
        Assert.Equal(NpgsqlDbType.Varchar, parameter.NpgsqlDbType);
    }

    [Fact]
    public void Single_char_mapping_sets_NpgsqlDbType()
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeof(char));
        var parameter = (NpgsqlParameter)mapping.CreateParameter(new NpgsqlCommand(), "p", "foo");
        Assert.Equal(NpgsqlDbType.Char, parameter.NpgsqlDbType);
    }

    [Fact]
    public void String_as_single_char_mapping_sets_NpgsqlDbType()
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeof(string), "char(1)");
        var parameter = (NpgsqlParameter)mapping.CreateParameter(new NpgsqlCommand(), "p", "foo");
        Assert.Equal(NpgsqlDbType.Char, parameter.NpgsqlDbType);
    }

    #region Array

    [Fact]
    public void Primitive_collection()
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeof(int[]));
        Assert.IsType<NpgsqlArrayTypeMapping>(mapping, exactMatch: false);
        Assert.Equal("integer[]", mapping.StoreType);
        Assert.Same(typeof(int[]), mapping.ClrType);
    }

    [Theory]
    [InlineData("integer[]", "integer", false)]
    [InlineData("integer[]", "integer", true)]
    [InlineData("bigint[]", "bigint", false)]
    [InlineData("bigint[]", "bigint", true)]
    public void Array_property_with_explicit_store_type(string storeType, string elementStoreType, bool useConverter)
    {
        var collection = CreateModelBuilder().Entity("Entity")
            .PrimitiveCollection<int[]>("Values")
            .HasColumnType(storeType);
        if (useConverter)
        {
            collection.ElementType().HasConversion(new ValueConverter<int, int>(v => v + 1, v => v - 1));
        }

        var mapping = Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(CreateTypeMappingSource().FindMapping((IProperty)collection.Metadata));

        Assert.Equal(storeType, mapping.StoreType);
        Assert.Equal(elementStoreType, mapping.ElementTypeMapping.StoreType);
        var expectedElements = useConverter ? "2,3" : "1,2";
        Assert.Equal($"ARRAY[{expectedElements}]::{storeType}", mapping.GenerateSqlLiteral(new[] { 1, 2 }));
    }

    [Theory]
    [InlineData(nameof(EnumArrayEntity.Values), "text")]
    [InlineData(nameof(EnumArrayEntity.VarcharValues), "varchar(16)")]
    public void Enum_array_property_with_explicit_text_store_type_uses_enum_names(string propertyName, string storeType)
    {
        using var context = new EnumArrayContext();
        var property = context.Model.FindEntityType(typeof(EnumArrayEntity))!.FindProperty(propertyName)!;
        var mapping = Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(property.GetRelationalTypeMapping());

        Assert.Equal(storeType, mapping.ElementTypeMapping.StoreType);
        Assert.Equal("Bank", mapping.ElementTypeMapping.Converter!.ConvertToProvider(TestEnum.Bank));
        Assert.Equal(TestEnum.Bank, mapping.ElementTypeMapping.Converter.ConvertFromProvider("Bank"));
        Assert.Equal("Bank", property.GetElementType()!.GetTypeMapping().Converter!.ConvertToProvider(TestEnum.Bank));
        Assert.Contains(
            $"""'Bank' = ANY (e."{propertyName}")""",
            context.Set<EnumArrayEntity>().Where(e => EF.Property<TestEnum[]>(e, propertyName).Contains(TestEnum.Bank)).ToQueryString());
    }

    [Fact]
    public void Nullable_enum_array_with_explicit_text_store_type_uses_enum_names()
    {
        using var context = new EnumArrayContext();
        var property = context.Model.FindEntityType(typeof(EnumArrayEntity))!.FindProperty(nameof(EnumArrayEntity.NullableValues))!;
        var mapping = Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(property.GetRelationalTypeMapping());
        var providerValues = Assert.IsType<string[]>(mapping.Converter!.ConvertToProvider(new TestEnum?[] { TestEnum.Bank, null }));

        Assert.Equal(["Bank", null], providerValues);
        Assert.Equal(
            new TestEnum?[] { TestEnum.Bank, null },
            Assert.IsType<TestEnum?[]>(mapping.Converter.ConvertFromProvider(providerValues)));
    }

    [Fact]
    public void Enum_array_property_with_explicit_numeric_conversion_preserves_conversion()
    {
        using var context = new EnumArrayContext();
        var property = context.Model.FindEntityType(typeof(EnumArrayEntity))!.FindProperty(nameof(EnumArrayEntity.NumericValues))!;
        var mapping = Assert.IsAssignableFrom<NpgsqlArrayTypeMapping>(property.GetRelationalTypeMapping());

        Assert.Equal("ARRAY['0']::text[]", mapping.GenerateSqlLiteral(new[] { TestEnum.Bank }));
        Assert.Equal(0, property.GetElementType()!.GetTypeMapping().Converter!.ConvertToProvider(TestEnum.Bank));
        Assert.Contains(
            """'0' = ANY (e."NumericValues")""",
            context.Set<EnumArrayEntity>().Where(e => e.NumericValues.Contains(TestEnum.Bank)).ToQueryString());
    }

    private enum TestEnum
    {
        Bank
    }

    private class EnumArrayEntity
    {
        public int Id { get; set; }
        public TestEnum[] Values { get; set; } = [];
        public TestEnum[] VarcharValues { get; set; } = [];
        public TestEnum?[] NullableValues { get; set; } = [];
        public TestEnum[] NumericValues { get; set; } = [];
    }

    private class EnumArrayContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseNpgsql("Host=localhost");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EnumArrayEntity>().PrimitiveCollection(e => e.Values).HasColumnType("text[]");
            modelBuilder.Entity<EnumArrayEntity>().PrimitiveCollection(e => e.VarcharValues).HasColumnType("varchar(16)[]");
            modelBuilder.Entity<EnumArrayEntity>().PrimitiveCollection(e => e.NullableValues).HasColumnType("text[]");
            modelBuilder.Entity<EnumArrayEntity>()
                .PrimitiveCollection(e => e.NumericValues).HasColumnType("text[]").ElementType(e => e.HasConversion<int>());
        }
    }

    [Fact]
    public void Array_over_type_mapping_with_value_converter_by_clr_type_array()
        => Array_over_type_mapping_with_value_converter(CreateTypeMappingSource().FindMapping(typeof(LTree[])), typeof(LTree[]));

    [Fact]
    public void Array_over_type_mapping_with_value_converter_by_clr_type_list()
        => Array_over_type_mapping_with_value_converter(CreateTypeMappingSource().FindMapping(typeof(List<LTree>)), typeof(List<LTree>));

    [Fact]
    public void Array_over_type_mapping_with_value_converter_by_store_type()
        => Array_over_type_mapping_with_value_converter(CreateTypeMappingSource().FindMapping("ltree[]"), typeof(List<LTree>));

    private void Array_over_type_mapping_with_value_converter(CoreTypeMapping mapping, Type expectedType)
    {
        var arrayMapping = (NpgsqlArrayTypeMapping)mapping;
        Assert.Equal("ltree[]", arrayMapping.StoreType);
        Assert.Same(expectedType, arrayMapping.ClrType);

        var elementMapping = arrayMapping.ElementTypeMapping;
        Assert.NotNull(elementMapping);
        Assert.Equal("ltree", elementMapping.StoreType);
        Assert.Same(typeof(LTree), elementMapping.ClrType);

        var arrayConverter = arrayMapping.Converter;
        Assert.NotNull(arrayConverter);
        Assert.Same(expectedType, arrayConverter.ModelClrType);
        Assert.Same(typeof(string[]), arrayConverter.ProviderClrType);

        Assert.Collection(
            (ICollection<string>)arrayConverter.ConvertToProvider(
                expectedType.IsArray
                    ? new LTree[] { new("foo"), new("bar") }
                    : new List<LTree> { new("foo"), new("bar") }),
            s => Assert.Equal("foo", s),
            s => Assert.Equal("bar", s));
    }

    #endregion Array

    #region Enum

    [Fact]
    public void Enum_mapping()
    {
        var source = CreateTypeMappingSource(configure: b => b.MapEnum<DummyEnum>("dummy_enum"));

        var mapping = source.FindMapping(typeof(DummyEnum));

        Assert.IsType<NpgsqlEnumTypeMapping>(mapping);
        Assert.Equal("dummy_enum", mapping.StoreType);
        Assert.Same(typeof(DummyEnum), mapping.ClrType);
        Assert.Same(typeof(DummyEnum), source.FindMapping("dummy_enum").ClrType);
        Assert.Same(typeof(DummyEnum), source.FindMapping(typeof(DummyEnum), "dummy_enum").ClrType);
        Assert.Null(source.FindMapping("unknown_enum"));
        Assert.Equal("integer", CreateTypeMappingSource().FindMapping(typeof(DummyEnum)).StoreType);
    }

    [Theory]
    [InlineData("dummy_enum", null)]
    [InlineData("other_enum", null)]
    [InlineData("dummy_enum", "other")]
    public void Enum_with_multiple_definitions_for_clr_type(string secondName, string secondSchema)
    {
        var source = CreateTypeMappingSource(
            configure: b => b.MapEnum<DummyEnum>("dummy_enum").MapEnum<DummyEnum>(secondName, secondSchema));

        Assert.Equal(
            $"Multiple enum definitions registered for CLR type '{typeof(DummyEnum).FullName}'.",
            Assert.Throws<InvalidOperationException>(() => source.FindMapping(typeof(DummyEnum))).Message);
    }

    [Theory]
    [InlineData(null, null, "dummy_enum", typeof(DummyEnum))]
    [InlineData(null, null, "dummy_enum", typeof(OtherDummyEnum))]
    [InlineData("test", "test", "test.dummy_enum", typeof(DummyEnum))]
    [InlineData("test", "test", "\"test\".\"dummy_enum\"", typeof(OtherDummyEnum))]
    [InlineData("one", "two", "dummy_enum", typeof(OtherDummyEnum))]
    public void Enum_with_multiple_definitions_for_store_type(
        string firstSchema, string secondSchema, string storeType, Type secondClrType)
    {
        var source = CreateTypeMappingSource(
            configure: b => b.MapEnum<DummyEnum>("dummy_enum", firstSchema)
                .MapEnum(secondClrType, "dummy_enum", secondSchema));
        var expectedMessage = $"Multiple enum definitions registered for store type '{storeType}'.";

        Assert.Equal(
            expectedMessage,
            Assert.Throws<InvalidOperationException>(() => source.FindMapping(storeType)).Message);
        Assert.Equal(
            expectedMessage,
            Assert.Throws<InvalidOperationException>(() => source.FindMapping(typeof(DummyEnum), storeType)).Message);
    }

    [Theory]
    [InlineData("one.dummy_enum", typeof(DummyEnum))]
    [InlineData("two.dummy_enum", typeof(OtherDummyEnum))]
    [InlineData("\"one\".\"dummy_enum\"", typeof(DummyEnum))]
    public void Enum_mapping_disambiguated_by_schema(string storeType, Type clrType)
    {
        var source = CreateTypeMappingSource(
            configure: b => b.MapEnum<DummyEnum>("dummy_enum", "one").MapEnum<OtherDummyEnum>("dummy_enum", "two"));

        Assert.Same(clrType, source.FindMapping(storeType).ClrType);
        Assert.Same(clrType, source.FindMapping(clrType, storeType).ClrType);
    }

    [Theory]
    [InlineData("first_enum")]
    [InlineData("second_enum")]
    public void Enum_mapping_disambiguated_by_store_type(string storeType)
    {
        var source = CreateTypeMappingSource(
            configure: b => b.MapEnum<DummyEnum>("first_enum").MapEnum<DummyEnum>("second_enum"));

        var mapping = source.FindMapping(typeof(DummyEnum), storeType);

        Assert.Same(typeof(DummyEnum), mapping.ClrType);
        Assert.Equal(storeType, mapping.StoreType);
    }

    #endregion Enum

    #region JSON

    [Fact]
    public void Json_structural()
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeof(JsonTypePlaceholder));
        Assert.Equal("jsonb", mapping.StoreType);
        Assert.Same(typeof(JsonTypePlaceholder), mapping.ClrType);
    }

    [Fact]
    public void Json_primitive_collection()
    {
        var mapping = CreateTypeMappingSource().FindMapping(typeof(int[]), "jsonb");
        Assert.Equal("jsonb", mapping.StoreType);
        Assert.Same(typeof(IEnumerable<int>), mapping.ClrType);

        var elementMapping = (RelationalTypeMapping)mapping.ElementTypeMapping;
        Assert.NotNull(elementMapping);
        Assert.Equal("integer", elementMapping.StoreType);
        Assert.Same(typeof(int), elementMapping.ClrType);
    }

    [Theory]
    [InlineData("jsonb")]
    [InlineData("json")]
    public void Json_byte_array(string storeType)
    {
        // byte[] mapped to json/jsonb is the raw UTF-8 JSON document, not a primitive collection of bytes
        var mapping = CreateTypeMappingSource().FindMapping(typeof(byte[]), storeType);
        Assert.IsType<NpgsqlJsonTypeMapping>(mapping);
        Assert.Equal(storeType, mapping.StoreType);
        Assert.Same(typeof(byte[]), mapping.ClrType);
        Assert.Null(mapping.ElementTypeMapping);
    }

    [Fact]
    public void Json_byte_array_configured_as_primitive_collection()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<ByteArrayEntity>().PrimitiveCollection(e => e.Bytes).HasColumnType("jsonb");
        var model = modelBuilder.FinalizeModel();

        var mapping = model.FindEntityType(typeof(ByteArrayEntity))!.FindProperty(nameof(ByteArrayEntity.Bytes))!
            .GetRelationalTypeMapping();
        Assert.Equal("jsonb", mapping.StoreType);

        var elementMapping = (RelationalTypeMapping)mapping.ElementTypeMapping;
        Assert.NotNull(elementMapping);
        Assert.Equal("smallint", elementMapping.StoreType);
        Assert.Same(typeof(byte), elementMapping.ClrType);
    }

    [Theory]
    [InlineData(typeof(JsonDocument[]))]
    [InlineData(typeof(List<JsonDocument>))]
    [InlineData(typeof(JsonElement[]))]
    [InlineData(typeof(List<JsonElement>))]
    public void Array_of_json_type(Type clrType)
    {
        var mapping = CreateTypeMappingSource().FindMapping(clrType);
        Assert.NotNull(mapping);
        var arrayMapping = Assert.IsType<NpgsqlArrayTypeMapping>(mapping, exactMatch: false);
        Assert.Equal("jsonb[]", arrayMapping.StoreType);
        Assert.Same(clrType, arrayMapping.ClrType);
    }

    #endregion JSON

    #region Multirange

    [Fact]
    public void Multirange_by_clr_type_across_pg_versions()
    {
        var mapping14 = CreateTypeMappingSource(postgresVersion: new Version(14, 0)).FindMapping(typeof(NpgsqlRange<int>[]))!;
        var mapping13 = CreateTypeMappingSource(postgresVersion: new Version(13, 0)).FindMapping(typeof(NpgsqlRange<int>[]))!;
        var mappingDefault = CreateTypeMappingSource().FindMapping(typeof(NpgsqlRange<int>[]))!;

        Assert.Equal("int4multirange", mapping14.StoreType);
        Assert.Equal("int4range[]", mapping13.StoreType);

        // See #2351 - we didn't put multiranges behind a version opt-in in 6.0, although the default PG version is still 12; this causes
        // anyone with arrays of ranges to fail if they upgrade to 6.0 with pre-14 PG.
        // Changing this in a patch would break people already using 6.0 with PG14, so multiranges are on by default unless users explicitly
        // specify < 14.
        // Once 14 is made the default version, this stuff can be removed.
        Assert.Equal("int4multirange", mappingDefault.StoreType);
    }

    [Fact]
    public void Multirange_by_store_type_across_pg_versions()
    {
        var mapping14 = CreateTypeMappingSource(postgresVersion: new Version(14, 0)).FindMapping("int4multirange")!;
        var mapping13 = CreateTypeMappingSource(postgresVersion: new Version(13, 0)).FindMapping("int4multirange");
        var mappingDefault = CreateTypeMappingSource().FindMapping("int4multirange")!;

        Assert.Same(typeof(List<NpgsqlRange<int>>), mapping14.ClrType);
        Assert.Null(mapping13);

        // See #2351 - we didn't put multiranges behind a version opt-in in 6.0, although the default PG version is still 12; this causes
        // anyone with arrays of ranges to fail if they upgrade to 6.0 with pre-14 PG.
        // Changing this in a patch would break people already using 6.0 with PG14, so multiranges are on by default unless users explicitly
        // specify < 14.
        // Once 14 is made the default version, this stuff can be removed.
        Assert.Same(typeof(List<NpgsqlRange<int>>), mappingDefault.ClrType);
    }

    #endregion Multirange

#nullable enable
    [Theory]
    [InlineData("integer", "integer", null, null, null, null)]
    [InlineData("integer[]", "integer[]", null, null, null, null)]
    [InlineData("foo.bar", "bar", "foo", null, null, null)]
    [InlineData("foo.bar[]", "foo.bar[]", null, null, null, null)]
    [InlineData("\"foo\"", "foo", null, null, null, null)]
    [InlineData("\"fo.o\"", "fo.o", null, null, null, null)]
    [InlineData("\"foo\".\"bar\"", "bar", "foo", null, null, null)]
    [InlineData("\"f\"\"oo\"", "f\"oo", null, null, null, null)]
    [InlineData("character varying", "character varying", null, null, null, null)]
    [InlineData("with_underscore", "with_underscore", null, null, null, null)]
    [InlineData("varchar(30)", "varchar", null, 30, null, null)]
    [InlineData("varchar(30)[]", "varchar(30)[]", null, null, null, null)]
    [InlineData("numeric(30)", "numeric", null, null, 30, null)]
    [InlineData("numeric(30,3)", "numeric", null, null, 30, 3)]
    public void ParseStoreType(string storeTypeName, string expectedName, string? expectedSchema, int? expectedSize, int? expectedPrecision, int? expectedScale)
    {
        NpgsqlTypeMappingSource.ParseStoreTypeName(
            storeTypeName, out var name, out var schema, out var size, out var precision, out var scale);

        Assert.Equal(expectedName, name);
        Assert.Equal(expectedSchema, schema);
        Assert.Equal(expectedSize, size);
        Assert.Equal(expectedPrecision, precision);
        Assert.Equal(expectedScale, scale);
    }
#nullable restore

    #region Support

    private NpgsqlTypeMappingSource CreateTypeMappingSource(
        Version postgresVersion = null, Action<NpgsqlDbContextOptionsBuilder> configure = null)
    {
        var builder = new DbContextOptionsBuilder();
        var npgsqlBuilder = new NpgsqlDbContextOptionsBuilder(builder);

        npgsqlBuilder.MapRange<float>("floatrange");
        npgsqlBuilder.MapRange<DummyType>("dummyrange", subtypeName: "dummy");
        npgsqlBuilder.SetPostgresVersion(postgresVersion);
        configure?.Invoke(npgsqlBuilder);

        var options = new NpgsqlSingletonOptions();
        options.Initialize(builder.Options);

        return new NpgsqlTypeMappingSource(
            new TypeMappingSourceDependencies(
                new ValueConverterSelector(new ValueConverterSelectorDependencies()),
                new JsonValueReaderWriterSource(new JsonValueReaderWriterSourceDependencies()),
                []),
            new RelationalTypeMappingSourceDependencies(
            [
                new NpgsqlNetTopologySuiteTypeMappingSourcePlugin(new NpgsqlNetTopologySuiteSingletonOptions()),
                    new DummyTypeMappingSourcePlugin()
            ]),
            new NpgsqlSqlGenerationHelper(new RelationalSqlGenerationHelperDependencies()),
            options);
    }

    private class DummyTypeMappingSourcePlugin : IRelationalTypeMappingSourcePlugin
    {
        public RelationalTypeMapping FindMapping(in RelationalTypeMappingInfo mappingInfo)
            => mappingInfo.StoreTypeName is not null
                ? mappingInfo.StoreTypeName == "dummy" && (mappingInfo.ClrType is null || mappingInfo.ClrType == typeof(DummyType))
                    ? _dummyMapping
                    : null
                : mappingInfo.ClrType == typeof(DummyType)
                    ? _dummyMapping
                    : null;

        private readonly DummyMapping _dummyMapping = new();

        private class DummyMapping : RelationalTypeMapping
        {
            // TODO: The DbType is a hack, we currently require of range subtype mapping that they other expose an NpgsqlDbType
            // or a DbType (from which NpgsqlDbType is computed), since RangeTypeMapping sends an NpgsqlDbType.
            // This means we currently don't support ranges over types without NpgsqlDbType, which are accessible via
            // NpgsqlParameter.DataTypeName
            public DummyMapping()
                : base("dummy", typeof(DummyType), System.Data.DbType.Guid)
            {
            }

            private DummyMapping(RelationalTypeMappingParameters parameters)
                : base(parameters)
            {
            }

            protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
                => new DummyMapping(parameters);
        }
    }

    private class DummyType;

    private class UnknownType;

    private enum DummyEnum
    {
        Value
    }

    private enum OtherDummyEnum
    {
        Value
    }

    private class ByteArrayEntity
    {
        public int Id { get; set; }
        public byte[] Bytes { get; set; }
    }

    protected IModel CreateEmptyModel()
        => CreateModelBuilder().Model.FinalizeModel();

    protected ModelBuilder CreateModelBuilder(Action<ModelConfigurationBuilder> configureConventions = null)
        => NpgsqlTestHelpers.Instance.CreateConventionBuilder(configureConventions: configureConventions);

    #endregion Support
}
