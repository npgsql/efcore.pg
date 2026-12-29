# Foreign key ON UPDATE actions

> [!NOTE]
> Configuring the `ON UPDATE` action is supported starting with version 12 of the EF provider.

By default, PostgreSQL rejects updating a principal key value that's still referenced by a foreign key. Use `OnUpdate()` to have the database apply another action to the referencing rows, such as updating them to the new value:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Order>()
        .HasOne(o => o.Product)
        .WithMany(p => p.Orders)
        .HasForeignKey(o => o.ProductCode)
        .HasPrincipalKey(p => p.Code)
        .OnUpdate(ReferentialAction.Cascade);
}
```

This creates the following constraint:

```sql
CONSTRAINT "FK_Orders_Products_ProductCode" FOREIGN KEY ("ProductCode") REFERENCES "Products" ("Code") ON UPDATE CASCADE
```

PostgreSQL doesn't support `ON UPDATE` actions for [temporal foreign keys](temporal-constraints.md).

This only affects the database: EF Core doesn't allow modifying key values of tracked entities, so the action applies to updates made outside of change tracking, such as raw SQL. Changing the action drops and re-creates the constraint in the migration, and the action is reverse engineered when scaffolding an existing database.
