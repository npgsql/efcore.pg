namespace Microsoft.EntityFrameworkCore;

public class ValueConvertersEndToEndNpgsqlTest(ValueConvertersEndToEndNpgsqlTest.ValueConvertersEndToEndNpgsqlFixture fixture)
    : ValueConvertersEndToEndTestBase<ValueConvertersEndToEndNpgsqlTest.ValueConvertersEndToEndNpgsqlFixture>(fixture)
{
    public override Task Can_insert_and_read_back_with_conversions(int[] valueOrder)
        => base.Can_insert_and_read_back_with_conversions(valueOrder);

    [ConditionalTheory]
    [InlineData(nameof(ConvertingEntity.BoolAsChar), "character(1)", false)]
    [InlineData(nameof(ConvertingEntity.BoolAsNullableChar), "character(1)", false)]
    [InlineData(nameof(ConvertingEntity.BoolAsString), "character varying(3)", false)]
    [InlineData(nameof(ConvertingEntity.BoolAsInt), "integer", false)]
    [InlineData(nameof(ConvertingEntity.BoolAsNullableString), "character varying(3)", false)]
    [InlineData(nameof(ConvertingEntity.BoolAsNullableInt), "integer", false)]
    [InlineData(nameof(ConvertingEntity.IntAsLong), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.IntAsNullableLong), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.BytesAsString), "text", false)]
    [InlineData(nameof(ConvertingEntity.BytesAsNullableString), "text", false)]
    [InlineData(nameof(ConvertingEntity.CharAsString), "character varying(1)", false)]
    [InlineData(nameof(ConvertingEntity.CharAsNullableString), "character varying(1)", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeOffsetToBinary), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeOffsetToNullableBinary), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeOffsetToString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeOffsetToNullableString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeToBinary), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeToNullableBinary), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeToString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.DateTimeToNullableString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.EnumToString), "text", false)]
    [InlineData(nameof(ConvertingEntity.EnumToNullableString), "text", false)]
    [InlineData(nameof(ConvertingEntity.EnumToNumber), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.EnumToNullableNumber), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.GuidToString), "character varying(36)", false)]
    [InlineData(nameof(ConvertingEntity.GuidToNullableString), "character varying(36)", false)]
    [InlineData(nameof(ConvertingEntity.GuidToBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.GuidToNullableBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.IPAddressToString), "character varying(45)", false)]
    [InlineData(nameof(ConvertingEntity.IPAddressToNullableString), "character varying(45)", false)]
    [InlineData(nameof(ConvertingEntity.IPAddressToBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.IPAddressToNullableBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.PhysicalAddressToString), "character varying(20)", false)]
    [InlineData(nameof(ConvertingEntity.PhysicalAddressToNullableString), "character varying(20)", false)]
    [InlineData(nameof(ConvertingEntity.PhysicalAddressToBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.PhysicalAddressToNullableBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.NumberToString), "character varying(64)", false)]
    [InlineData(nameof(ConvertingEntity.NumberToNullableString), "character varying(64)", false)]
    [InlineData(nameof(ConvertingEntity.NumberToBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.NumberToNullableBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.StringToBool), "boolean", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableBool), "boolean", false)]
    [InlineData(nameof(ConvertingEntity.StringToBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableBytes), "bytea", false)]
    [InlineData(nameof(ConvertingEntity.StringToChar), "character(1)", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableChar), "character(1)", false)]
    [InlineData(nameof(ConvertingEntity.StringToDateTime), "timestamp without time zone", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableDateTime), "timestamp without time zone", false)]
    // [InlineData(nameof(ConvertingEntity.StringToDateTimeOffset), "timestamp with time zone", false)]
    // [InlineData(nameof(ConvertingEntity.StringToNullableDateTimeOffset), "timestamp with time zone", false)]
    [InlineData(nameof(ConvertingEntity.StringToEnum), "integer", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableEnum), "integer", false)]
    [InlineData(nameof(ConvertingEntity.StringToGuid), "uuid", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableGuid), "uuid", false)]
    [InlineData(nameof(ConvertingEntity.StringToNumber), "smallint", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableNumber), "smallint", false)]
    [InlineData(nameof(ConvertingEntity.StringToTimeSpan), "interval", false)]
    [InlineData(nameof(ConvertingEntity.StringToNullableTimeSpan), "interval", false)]
    [InlineData(nameof(ConvertingEntity.TimeSpanToTicks), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.TimeSpanToNullableTicks), "bigint", false)]
    [InlineData(nameof(ConvertingEntity.TimeSpanToString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.TimeSpanToNullableString), "character varying(48)", false)]
    [InlineData(nameof(ConvertingEntity.UriToString), "text", false)]
    [InlineData(nameof(ConvertingEntity.UriToNullableString), "text", false)]
    [InlineData(nameof(ConvertingEntity.NullableCharAsString), "character varying(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableCharAsNullableString), "character varying(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsChar), "character(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsNullableChar), "character(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsString), "character varying(3)", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsNullableString), "character varying(3)", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsInt), "integer", true)]
    [InlineData(nameof(ConvertingEntity.NullableBoolAsNullableInt), "integer", true)]
    [InlineData(nameof(ConvertingEntity.NullableIntAsLong), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableIntAsNullableLong), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableBytesAsString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullableBytesAsNullableString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeOffsetToBinary), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeOffsetToNullableBinary), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeOffsetToString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeOffsetToNullableString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeToBinary), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeToNullableBinary), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeToString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableDateTimeToNullableString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableEnumToString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullableEnumToNullableString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullableEnumToNumber), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableEnumToNullableNumber), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableGuidToString), "character varying(36)", true)]
    [InlineData(nameof(ConvertingEntity.NullableGuidToNullableString), "character varying(36)", true)]
    [InlineData(nameof(ConvertingEntity.NullableGuidToBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableGuidToNullableBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableIPAddressToString), "character varying(45)", true)]
    [InlineData(nameof(ConvertingEntity.NullableIPAddressToNullableString), "character varying(45)", true)]
    [InlineData(nameof(ConvertingEntity.NullableIPAddressToBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableIPAddressToNullableBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullablePhysicalAddressToString), "character varying(20)", true)]
    [InlineData(nameof(ConvertingEntity.NullablePhysicalAddressToNullableString), "character varying(20)", true)]
    [InlineData(nameof(ConvertingEntity.NullablePhysicalAddressToBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullablePhysicalAddressToNullableBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableNumberToString), "character varying(64)", true)]
    [InlineData(nameof(ConvertingEntity.NullableNumberToNullableString), "character varying(64)", true)]
    [InlineData(nameof(ConvertingEntity.NullableNumberToBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableNumberToNullableBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToBool), "boolean", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableBool), "boolean", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableBytes), "bytea", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToChar), "character(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableChar), "character(1)", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToDateTime), "timestamp without time zone", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableDateTime), "timestamp without time zone", true)]
    //[InlineData(nameof(ConvertingEntity.NullableStringToDateTimeOffset), "timestamp with time zone", true)]
    //[InlineData(nameof(ConvertingEntity.NullableStringToNullableDateTimeOffset), "timestamp with time zone", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToEnum), "integer", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableEnum), "integer", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToGuid), "uuid", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableGuid), "uuid", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNumber), "smallint", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableNumber), "smallint", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToTimeSpan), "interval", true)]
    [InlineData(nameof(ConvertingEntity.NullableStringToNullableTimeSpan), "interval", true)]
    [InlineData(nameof(ConvertingEntity.NullableTimeSpanToTicks), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableTimeSpanToNullableTicks), "bigint", true)]
    [InlineData(nameof(ConvertingEntity.NullableTimeSpanToString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableTimeSpanToNullableString), "character varying(48)", true)]
    [InlineData(nameof(ConvertingEntity.NullableUriToString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullableUriToNullableString), "text", true)]
    [InlineData(nameof(ConvertingEntity.NullStringToNonNullString), "text", false)]
    [InlineData(nameof(ConvertingEntity.NonNullStringToNullString), "text", true)]
    public virtual void Properties_with_conversions_map_to_appropriately_null_columns(
        string propertyName,
        string databaseType,
        bool isNullable)
    {
        using var context = CreateContext();

        var property = context.Model.FindEntityType(typeof(ConvertingEntity))!.FindProperty(propertyName);

        Assert.Equal(databaseType, property!.GetColumnType());
        Assert.Equal(isNullable, property!.IsNullable);
    }

    [ConditionalFact]
    public async Task Can_insert_and_read_back_with_value_converted_array()
    {
        await using var ctx = CreateContext();

        var entity = new ValueConvertedArrayEntity { Values = [new(8), new(9)] };
        ctx.Add(entity);
        await ctx.SaveChangesAsync();

        var id = entity.Id;
        ctx.ChangeTracker.Clear();

        entity = await ctx.Set<ValueConvertedArrayEntity>().SingleAsync(v => v.Id == id);
        Assert.Equal(8, entity.Values[0].Value);
        Assert.Equal(9, entity.Values[1].Value);
    }

    [ConditionalFact]
    public async Task Can_insert_and_query_enum_array_with_explicit_text_type_without_converter()
    {
        await using var context = CreateContext();

        var entity = new ValueConvertedArrayEntity
        {
            Values = [],
            EnumValuesDefaultText = [SomeEnum.NoValue, SomeEnum.FirstValue]
        };
        context.Add(entity);
        await context.SaveChangesAsync();

        var id = entity.Id;
        context.ChangeTracker.Clear();

        var sql = """
SELECT "EnumValuesDefaultText" AS "Value" FROM "ValueConvertedArrayEntity" WHERE "Id" = {0}
""";
        var storedValues = await context.Database.SqlQueryRaw<string[]>(sql, id).SingleAsync();
        Assert.Equal(["NoValue", "FirstValue"], storedValues);

        var query = context.Set<ValueConvertedArrayEntity>().Where(e => e.Id == id);
        var value = SomeEnum.FirstValue;
        var constantQuery = query.Where(e => e.EnumValuesDefaultText.Contains(SomeEnum.FirstValue))
            .Select(e => e.EnumValuesDefaultText);
        var parameterQuery = query.Where(e => e.EnumValuesDefaultText.Contains(value))
            .Select(e => e.EnumValuesDefaultText);

        Assert.Equal(
            $$"""
-- @id='{{id}}'
SELECT v."EnumValuesDefaultText"
FROM "ValueConvertedArrayEntity" AS v
WHERE v."Id" = @id AND 'FirstValue' = ANY (v."EnumValuesDefaultText")
""",
            constantQuery.ToQueryString());
        Assert.Equal(
            $$"""
-- @id='{{id}}'
-- @value='FirstValue' (Nullable = false)
SELECT v."EnumValuesDefaultText"
FROM "ValueConvertedArrayEntity" AS v
WHERE v."Id" = @id AND @value = ANY (v."EnumValuesDefaultText")
""",
            parameterQuery.ToQueryString());

        Assert.Equal([SomeEnum.NoValue, SomeEnum.FirstValue], await constantQuery.SingleAsync());
        Assert.Equal([SomeEnum.NoValue, SomeEnum.FirstValue], await parameterQuery.SingleAsync());
    }

    [ConditionalTheory]
    [InlineData(nameof(ValueConvertedArrayEntity.EnumValues), "text")]
    [InlineData(nameof(ValueConvertedArrayEntity.EnumValuesText), "text")]
    [InlineData(nameof(ValueConvertedArrayEntity.EnumValuesVarchar), "varchar(16)")]
    public async Task Can_insert_and_query_array_with_custom_element_converter(string propertyName, string elementStoreType)
    {
        await using var context = CreateContext();

        var entity = new ValueConvertedArrayEntity { Values = [] };
        context.Add(entity);
        context.Entry(entity).Property<SomeEnum[]>(propertyName).CurrentValue = [SomeEnum.NoValue, SomeEnum.FirstValue];
        await context.SaveChangesAsync();

        var id = entity.Id;
        context.ChangeTracker.Clear();

        var mapping = context.Model.FindEntityType(typeof(ValueConvertedArrayEntity))!
            .FindProperty(propertyName)!.GetRelationalTypeMapping();
        Assert.Equal(elementStoreType, Assert.IsAssignableFrom<RelationalTypeMapping>(mapping.ElementTypeMapping).StoreType);

        var sql = $$"""
SELECT "{{propertyName}}" AS "Value" FROM "ValueConvertedArrayEntity" WHERE "Id" = {0}
""";
        var storedValues = await context.Database.SqlQueryRaw<string[]>(sql, id).SingleAsync();
        Assert.Equal(["no-value", "first-value"], storedValues);

        var query = context.Set<ValueConvertedArrayEntity>()
            .Where(e => e.Id == id && EF.Property<SomeEnum[]>(e, propertyName).Contains(SomeEnum.FirstValue));
        Assert.Contains($"""'first-value' = ANY (v."{propertyName}")""", query.ToQueryString());

        entity = await query.SingleAsync();
        Assert.Equal(
            [SomeEnum.NoValue, SomeEnum.FirstValue],
            context.Entry(entity).Property<SomeEnum[]>(propertyName).CurrentValue);
    }

    public class ValueConvertersEndToEndNpgsqlFixture : ValueConvertersEndToEndFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory
            => NpgsqlTestStoreFactory.Instance;

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            modelBuilder.Entity<ConvertingEntity>(
                b =>
                {
                    // We map DateTimeOffset to PG 'timestamp with time zone', which doesn't store the time zone - so lossless
                    // round-tripping is impossible.
                    b.Ignore(e => e.StringToDateTimeOffset);
                    b.Ignore(e => e.StringToNullableDateTimeOffset);
                    b.Ignore(e => e.NullableStringToDateTimeOffset);
                    b.Ignore(e => e.NullableStringToNullableDateTimeOffset);

                    b.Property(e => e.StringToDateTime).HasColumnType("timestamp without time zone");
                    b.Property(e => e.StringToNullableDateTime).HasColumnType("timestamp without time zone");
                    b.Property(e => e.NullableStringToDateTime).HasColumnType("timestamp without time zone");
                    b.Property(e => e.NullableStringToNullableDateTime).HasColumnType("timestamp without time zone");
                });

            // Add some Npgsql-specific value conversion scenarios
            modelBuilder.Entity<ValueConvertedArrayEntity>()
                .PrimitiveCollection(x => x.Values)
                .ElementType(e => e.HasConversion(typeof(IntWrapperConverter)));

            modelBuilder.Entity<ValueConvertedArrayEntity>()
                .PrimitiveCollection(e => e.EnumValues)
                .ElementType(e => e.HasConversion<SomeEnumConverter>());

            modelBuilder.Entity<ValueConvertedArrayEntity>()
                .PrimitiveCollection(e => e.EnumValuesText)
                .HasColumnType("text[]")
                .ElementType(e => e.HasConversion<SomeEnumConverter>());

            modelBuilder.Entity<ValueConvertedArrayEntity>()
                .PrimitiveCollection(e => e.EnumValuesDefaultText)
                .HasColumnType("text[]");

            modelBuilder.Entity<ValueConvertedArrayEntity>()
                .PrimitiveCollection(e => e.EnumValuesVarchar)
                .HasColumnType("varchar(16)[]")
                .ElementType(e => e.HasConversion<SomeEnumConverter>());
        }

        private class IntWrapperConverter() : ValueConverter<IntWrapper, int>(iw => iw.Value, i => new IntWrapper(i));

        private class SomeEnumConverter() : ValueConverter<SomeEnum, string>(
            value => value == SomeEnum.NoValue ? "no-value" : "first-value",
            value => value == "no-value" ? SomeEnum.NoValue : SomeEnum.FirstValue);
    }

    public class ValueConvertedArrayEntity
    {
        public int Id { get; set; }
        public IntWrapper[] Values { get; set; } = null!;
        public SomeEnum[] EnumValues { get; set; } = [];
        public SomeEnum[] EnumValuesText { get; set; } = [];
        public SomeEnum[] EnumValuesDefaultText { get; set; } = [];
        public SomeEnum[] EnumValuesVarchar { get; set; } = [];
    }

    public enum SomeEnum
    {
        NoValue,
        FirstValue
    }

    public class IntWrapper(int value) : IEquatable<IntWrapper>
    {
        public int Value { get; } = value;

        public bool Equals(IntWrapper? other)
            => other is not null && Value == other.Value;

        public override bool Equals(object? obj)
            => obj is IntWrapper other && Equals(other);

        public override int GetHashCode()
            => Value.GetHashCode();
    }
}
