namespace ShowQL.Core.Models;

public enum SqlDialect
{
    PostgreSql,
    SqlServer,
    MySql,
    Sqlite
}

public enum Cardinality
{
    OneToOne,
    OneToMany,
    ManyToMany
}

public enum ReferentialAction
{
    NoAction,
    Cascade,
    SetNull,
    Restrict
}