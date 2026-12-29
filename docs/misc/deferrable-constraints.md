# Deferrable constraints

> [!NOTE]
> Deferrable constraints are supported starting with version 12 of the EF provider.

By default, PostgreSQL checks constraints immediately after each statement. Foreign key, primary key and unique constraints can instead be declared *deferrable*, so that they're checked at the end of the transaction. This allows, for example, inserting rows that reference each other in a cycle, or deleting and re-inserting rows out of dependency order, within one transaction.

Deferrability is configured with `HasDeferrability()`, which accepts one of the following values:

| `ConstraintDeferrability`     | SQL                              | Meaning                                                               |
|-------------------------------|----------------------------------|-----------------------------------------------------------------------|
| `NotDeferrable` (the default) |                                  | Always checked after each statement.                                  |
| `InitiallyImmediate`          | `DEFERRABLE INITIALLY IMMEDIATE` | Checked after each statement, unless deferred with `SET CONSTRAINTS`. |
| `InitiallyDeferred`           | `DEFERRABLE INITIALLY DEFERRED`  | Checked at the end of the transaction.                                |

## Foreign keys

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Employee>()
        .HasOne(e => e.Company)
        .WithMany(c => c.Employees)
        .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
}
```

This creates the following constraint:

```sql
CONSTRAINT "FK_Employees_Companies_CompanyId" FOREIGN KEY ("CompanyId") REFERENCES "Companies" ("Id") ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
```

> [!WARNING]
> PostgreSQL only defers checking the constraint. Actions such as `ON DELETE CASCADE`, `SET NULL` and `RESTRICT` still take effect immediately, so with the constraint above, deleting a company and re-inserting it in the same transaction deletes its employees. To delete and re-insert referenced rows, use `OnDelete(DeleteBehavior.NoAction)`.

A constraint that is `InitiallyImmediate` can be deferred for the current transaction with raw SQL:

```csharp
await using var transaction = await context.Database.BeginTransactionAsync();
await context.Database.ExecuteSqlRawAsync("""SET CONSTRAINTS "FK_Employees_Companies_CompanyId" DEFERRED""");
```

If a deferred constraint is violated, `SaveChanges()` throws a `DbUpdateException` as usual. But if you start the transaction yourself, the constraint is only checked when you commit it, and `Commit()` throws a `PostgresException`.

## Primary and alternate keys

```csharp
modelBuilder.Entity<Slot>(b =>
{
    b.HasKey(s => s.Id).HasDeferrability(ConstraintDeferrability.InitiallyImmediate);
    b.HasAlternateKey(s => s.Position).HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
});
```

PostgreSQL doesn't allow a foreign key to reference a deferrable primary key or unique constraint, so a deferrable key can't be the principal key of a relationship. Unique *indexes* (`HasIndex(...).IsUnique()`) can't be deferrable either: only constraints can.

## Migrations and scaffolding

Changing the deferrability of a constraint drops and re-creates it in the migration. In hand-written migrations, call `HasDeferrability()` on the result of `AddForeignKey()`, `AddPrimaryKey()` and `AddUniqueConstraint()`, or of `table.ForeignKey()`, `table.PrimaryKey()` and `table.UniqueConstraint()` in `CreateTable()`.

PostgreSQL can't alter a table while checks of deferred constraints are pending, so migrations run `SET CONSTRAINTS ALL IMMEDIATE` before altering a table whose data they changed. This doesn't cover data changed with `migrationBuilder.Sql()`, by an `ON UPDATE` action, or by an earlier migration in the same transaction, e.g. if you call `Migrate()` within your own transaction. In those cases, run it yourself after changing the data:

```csharp
migrationBuilder.Sql("SET CONSTRAINTS ALL IMMEDIATE;");
```

When scaffolding an existing database, the deferrability of primary keys and foreign keys is reverse engineered. Unique constraints are scaffolded as unique indexes, which can't be deferrable.
