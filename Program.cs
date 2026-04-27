using System.Data;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Microsoft.Data.Sqlite;

// ── Seed an in-memory SQLite database ────────────────────────────────────────
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();

var setup = connection.CreateCommand();
setup.CommandText = """
    CREATE TABLE tbl_users (
        Id       INTEGER PRIMARY KEY,
        FullName TEXT    NOT NULL,
        Email    TEXT    NOT NULL,
        Age      INTEGER NOT NULL,
        IsActive INTEGER NOT NULL DEFAULT 1
    );
    INSERT INTO tbl_users VALUES (1, 'Alice Mwangi',  'alice@example.com',  32, 1);
    INSERT INTO tbl_users VALUES (2, 'Bob Otieno',    'bob@example.com',    24, 1);
    INSERT INTO tbl_users VALUES (3, 'Carol Njeri',   'carol@example.com',  41, 0);
    INSERT INTO tbl_users VALUES (4, 'David Kamau',   'david@example.com',  29, 1);
    INSERT INTO tbl_users VALUES (5, 'Eve Wanjiku',   'eve@example.com',    35, 1);
    """;
setup.ExecuteNonQuery();

Console.WriteLine("=== Mini ORM — Live Demo ===\n");


// STAGE 2 — REFLECTION

//Read the table name from an attribute 
Console.WriteLine(OrmHelper.GetTableName<User>());   // tbl_users
Console.WriteLine();

//Read column names from the model 
Console.WriteLine("-- Stage 2b: Column names via reflection");
foreach (var col in OrmHelper.GetColumns<User>())
    Console.WriteLine($"  {col.PropertyName} -> {col.ColumnName}");
Console.WriteLine();

// ── 2c: Build an INSERT statement from any object ─────────────────────────────
Console.WriteLine("-- Stage 2c: Auto-generated INSERT");
var newUser = new User { Id = 99, FullName = "Frank Demo", Email = "frank@demo.com", Age = 27, IsActive = true };
Console.WriteLine(OrmHelper.BuildInsert(newUser));
Console.WriteLine();

// ── 2d: Map a DataReader row back to a typed object ───────────────────────────
Console.WriteLine("-- Stage 2d: DataReader -> typed object via reflection");
var cmd2d = connection.CreateCommand();
cmd2d.CommandText = "SELECT * FROM tbl_users WHERE Id = 1";
using var rdr2d = cmd2d.ExecuteReader();
rdr2d.Read();
var mapped = OrmHelper.MapRow<User>(rdr2d);
Console.WriteLine($"  Mapped: {mapped.FullName}, Age {mapped.Age}");
Console.WriteLine();


// =============================================================================
// STAGE 3 — EXPRESSION TREES
// =============================================================================

// ── 3a: Translate a simple predicate ─────────────────────────────────────────
Console.WriteLine("-- Stage 3a: Expression tree -> SQL WHERE");
Expression<Func<User, bool>> pred1 = u => u.Age > 30;
Console.WriteLine("  C# : u => u.Age > 30");
Console.WriteLine($"  SQL: {WhereTranslator.Translate(pred1)}");
Console.WriteLine();

// ── 3b: AND / OR compound predicates ─────────────────────────────────────────
Console.WriteLine("-- Stage 3b: Compound AND predicate");
Expression<Func<User, bool>> pred2 = u => u.FullName == "Alice Mwangi" && u.Age < 40;
Console.WriteLine("  C# : u => u.FullName == \"Alice Mwangi\" && u.Age < 40");
Console.WriteLine($"  SQL: {WhereTranslator.Translate(pred2)}");
Console.WriteLine();

// ── 3c: Boolean flag (no right-hand side) ────────────────────────────────────
Console.WriteLine("-- Stage 3c: Boolean member access");
Expression<Func<User, bool>> pred3 = u => u.IsActive;
Console.WriteLine("  C# : u => u.IsActive");
Console.WriteLine($"  SQL: {WhereTranslator.Translate(pred3)}");
Console.WriteLine();


// =============================================================================
// STAGE 4 — QUERYBUILDER (the full fluent API)
// =============================================================================

// ── 4a: Show the generated SQL before hitting the DB ─────────────────────────
Console.WriteLine("-- Stage 4a: QueryBuilder SQL output");
var sql4a = new QueryBuilder<User>()
    .Where(u => u.Age > 25)
    .Take(3)
    .ToSql();
Console.WriteLine($"  {sql4a}");
Console.WriteLine();

// ── 4b: Execute and get real results ─────────────────────────────────────────
Console.WriteLine("-- Stage 4b: Real query results");
var results4b = new QueryBuilder<User>()
    .Where(u => u.IsActive)
    .OrderBy(u => u.Age)
    .Take(3)
    .ToList(connection);

foreach (var u in results4b)
    Console.WriteLine($"  {u.FullName} (age {u.Age})");
Console.WriteLine();

// ── 4c: No WHERE clause (select all) ─────────────────────────────────────────
Console.WriteLine("-- Stage 4c: Select all users");
var all = new QueryBuilder<User>().ToList(connection);
Console.WriteLine($"  Total users returned: {all.Count}");
Console.WriteLine();


// =============================================================================
// STAGE 5 — ATTRIBUTES ([Table], [Column], [Key])
// =============================================================================

// ── 5a: Show that attributes drive column mapping ─────────────────────────────
Console.WriteLine("-- Stage 5a: Attribute-driven mapping");
Console.WriteLine($"  Table : {OrmHelper.GetTableName<User>()}");
foreach (var col in OrmHelper.GetColumns<User>())
{
    var keyMarker = col.IsPrimaryKey ? " [PK]" : "";
    Console.WriteLine($"  {col.PropertyName,-12} -> {col.ColumnName,-12}{keyMarker}");
}
Console.WriteLine();

// ── 5b: Side-by-side EF comparison (print only, not runnable here) ───────────
Console.WriteLine("-- Stage 5b: EF equivalent (for comparison)");
Console.WriteLine("  // EF does exactly this — same attributes, same reflection loop");
Console.WriteLine("  // [Table(\"tbl_users\")]  [Column(\"full_name\")]  [Key]");
Console.WriteLine();


// =============================================================================
// STAGE 6 — FULL DEMO (everything together)
// =============================================================================

Console.WriteLine("-- Stage 6: Full ORM end-to-end");
Console.WriteLine();

// Same surface API as EF
var activeAdults = new QueryBuilder<User>()
    .Where(u => u.IsActive && u.Age > 25)
    .OrderBy(u => u.FullName)
    .Take(10)
    .ToList(connection);

Console.WriteLine($"  Generated SQL: {new QueryBuilder<User>().Where(u => u.IsActive && u.Age > 25).OrderBy(u => u.FullName).Take(10).ToSql()}");
Console.WriteLine();
Console.WriteLine("  Results:");
foreach (var u in activeAdults)
    Console.WriteLine($"    {u.FullName,-18} | age {u.Age} | active: {u.IsActive}");

Console.WriteLine();
Console.WriteLine("=== Demo complete. Questions? ===");


// =============================================================================
//  MODEL
// =============================================================================

[Table("tbl_users")]
public class User
{
    [Key]
    public int Id { get; set; }

    [Column("FullName")]
    public string FullName { get; set; } = "";

    [Column("Email")]
    public string Email { get; set; } = "";

    public int Age { get; set; }

    public bool IsActive { get; set; }
}


// =============================================================================
//  CUSTOM ATTRIBUTES  (Stage 5)
// =============================================================================

[AttributeUsage(AttributeTargets.Class)]
public class TableAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Property)]
public class ColumnAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Property)]
public class KeyAttribute : Attribute { }


// =============================================================================
//  ORM HELPER — reflection utilities  (Stage 2)
// =============================================================================

public static class OrmHelper
{
    // ── Table name: attribute if present, else class name + "s" ──────────────
    public static string GetTableName<T>()
    {
        var attr = typeof(T).GetCustomAttribute<TableAttribute>();
        return attr?.Name ?? typeof(T).Name + "s";
    }

    // ── Column descriptors: handles [Column] rename and [Key] flag ────────────
    public static IEnumerable<ColumnDescriptor> GetColumns<T>()
    {
        return typeof(T).GetProperties().Select(p =>
        {
            var colAttr = p.GetCustomAttribute<ColumnAttribute>();
            var isKey   = p.GetCustomAttribute<KeyAttribute>() != null;
            return new ColumnDescriptor(
                PropertyName: p.Name,
                ColumnName:   colAttr?.Name ?? p.Name,
                Property:     p,
                IsPrimaryKey: isKey
            );
        });
    }

    // ── Build a raw INSERT (demo only — use parameterised queries in production) ─
    public static string BuildInsert<T>(T obj) where T : notnull
    {
        var cols = GetColumns<T>().Where(c => !c.IsPrimaryKey).ToList();
        var table = GetTableName<T>();
        var colNames = string.Join(", ", cols.Select(c => c.ColumnName));
        var values   = string.Join(", ", cols.Select(c =>
        {
            var val = c.Property.GetValue(obj);
            return val is bool b ? (b ? "1" : "0") : $"'{val}'";
        }));
        return $"INSERT INTO {table} ({colNames}) VALUES ({values})";
    }

    // ── Map a single DataReader row to a typed object ──────────────────────────
    public static T MapRow<T>(IDataRecord row) where T : new()
    {
        var obj  = new T();
        var cols = GetColumns<T>().ToList();

        foreach (var col in cols)
        {
            try
            {
                var ordinal = row.GetOrdinal(col.ColumnName);
                if (row.IsDBNull(ordinal)) continue;

                var raw       = row.GetValue(ordinal);
                var propType  = Nullable.GetUnderlyingType(col.Property.PropertyType)
                                ?? col.Property.PropertyType;

                // SQLite stores booleans as integers
                object converted = propType == typeof(bool)
                    ? Convert.ToInt64(raw) != 0
                    : Convert.ChangeType(raw, propType);

                col.Property.SetValue(obj, converted);
            }
            catch (IndexOutOfRangeException) { /* column not in result set */ }
        }

        return obj;
    }
}

public record ColumnDescriptor(
    string       PropertyName,
    string       ColumnName,
    PropertyInfo Property,
    bool         IsPrimaryKey
);


// =============================================================================
//  WHERE TRANSLATOR — expression tree visitor  (Stage 3)
// =============================================================================

public class WhereTranslator : ExpressionVisitor
{
    private readonly StringBuilder _sb = new();

    public static string Translate<T>(Expression<Func<T, bool>> predicate)
    {
        var visitor = new WhereTranslator();
        visitor.Visit(predicate.Body);
        return "WHERE " + visitor._sb;
    }

    // ── Binary: u.Age > 30,  u.Name == "Alice",  left && right ───────────────
    protected override Expression VisitBinary(BinaryExpression node)
    {
        _sb.Append('(');
        Visit(node.Left);

        _sb.Append(node.NodeType switch
        {
            ExpressionType.Equal              => " = ",
            ExpressionType.NotEqual           => " <> ",
            ExpressionType.GreaterThan        => " > ",
            ExpressionType.GreaterThanOrEqual => " >= ",
            ExpressionType.LessThan           => " < ",
            ExpressionType.LessThanOrEqual    => " <= ",
            ExpressionType.AndAlso            => " AND ",
            ExpressionType.OrElse             => " OR ",
            _ => throw new NotSupportedException($"Operator {node.NodeType} is not supported")
        });

        Visit(node.Right);
        _sb.Append(')');
        return node;
    }

    // ── Member access: u.Age, u.FullName, u.IsActive ─────────────────────────
    protected override Expression VisitMember(MemberExpression node)
    {
        if (node.Expression is ParameterExpression)
        {
            // Map property name -> column name via [Column] attribute
            var colAttr = node.Member.GetCustomAttribute<ColumnAttribute>();
            _sb.Append(colAttr?.Name ?? node.Member.Name);
        }
        else
        {
            // Captured variable: evaluate and treat as constant
            var value = Expression.Lambda(node).Compile().DynamicInvoke();
            AppendValue(value);
        }
        return node;
    }

    // ── Constant: 30, "Alice", true ───────────────────────────────────────────
    protected override Expression VisitConstant(ConstantExpression node)
    {
        AppendValue(node.Value);
        return node;
    }

    // ── Boolean flag: u => u.IsActive (no explicit == true) ──────────────────
    protected override Expression VisitUnary(UnaryExpression node)
    {
        if (node.NodeType == ExpressionType.Not)
        {
            _sb.Append("NOT ");
            Visit(node.Operand);
            return node;
        }
        return base.VisitUnary(node);
    }

    // Handle standalone boolean member: u => u.IsActive
    private void AppendMemberAsBool(MemberExpression node)
    {
        var colAttr = node.Member.GetCustomAttribute<ColumnAttribute>();
        _sb.Append(colAttr?.Name ?? node.Member.Name);
        _sb.Append(" = 1");
    }

    protected override Expression VisitLambda<T>(Expression<T> node)
    {
        // If the body is just a boolean member access (u => u.IsActive), emit "IsActive = 1"
        if (node.Body is MemberExpression mem &&
            mem.Type == typeof(bool))
        {
            AppendMemberAsBool(mem);
            return node;
        }
        return base.VisitLambda(node);
    }

    private void AppendValue(object? value)
    {
        switch (value)
        {
            case null:    _sb.Append("NULL");                   break;
            case bool b:  _sb.Append(b ? "1" : "0");           break;
            case string s:_sb.Append($"'{s.Replace("'", "''")}'"); break;
            default:      _sb.Append(value);                    break;
        }
    }
}


// =============================================================================
//  QUERY BUILDER — the fluent API  (Stage 4)
// =============================================================================

public class QueryBuilder<T> where T : new()
{
    private Expression<Func<T, bool>>? _where;
    private LambdaExpression?          _orderBy;
    private int?                       _limit;

    public QueryBuilder<T> Where(Expression<Func<T, bool>> predicate)
    {
        _where = predicate;
        return this;
    }

    public QueryBuilder<T> OrderBy<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        _orderBy = keySelector;
        return this;
    }

    public QueryBuilder<T> Take(int count)
    {
        _limit = count;
        return this;
    }

    // ── Emit SQL without executing ────────────────────────────────────────────
    public string ToSql()
    {
        var sql = new StringBuilder();
        sql.Append($"SELECT * FROM {OrmHelper.GetTableName<T>()}");

        if (_where != null)
            sql.Append(" " + WhereTranslator.Translate(_where));

        if (_orderBy != null)
        {
            var memberName = (_orderBy.Body as MemberExpression)?.Member.Name
                             ?? throw new InvalidOperationException("OrderBy must be a simple property access");
            var col = typeof(T).GetProperty(memberName)?.GetCustomAttribute<ColumnAttribute>();
            sql.Append($" ORDER BY {col?.Name ?? memberName}");
        }

        if (_limit.HasValue)
            sql.Append($" LIMIT {_limit.Value}");

        return sql.ToString();
    }

    // ── Execute and return typed list ─────────────────────────────────────────
    public List<T> ToList(IDbConnection conn)
    {
        using var cmd    = conn.CreateCommand();
        cmd.CommandText  = ToSql();
        using var reader = cmd.ExecuteReader();

        var results = new List<T>();
        while (reader.Read())
            results.Add(OrmHelper.MapRow<T>(reader));

        return results;
    }

    // ── Convenience: first or default ────────────────────────────────────────
    public T? FirstOrDefault(IDbConnection conn)
        => Take(1).ToList(conn).FirstOrDefault();

    // ── Count without fetching rows ───────────────────────────────────────────
    public int Count(IDbConnection conn)
    {
        var countSql = ToSql().Replace("SELECT *", "SELECT COUNT(*)");
        using var cmd   = conn.CreateCommand();
        cmd.CommandText = countSql;
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
