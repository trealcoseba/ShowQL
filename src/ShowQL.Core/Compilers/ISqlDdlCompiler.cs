using ShowQL.Core.Models;

namespace ShowQL.Core.Compilers;

public interface ISqlDdlCompiler
{
    SqlDialect Dialect { get; }
    string Compile(SchemaGraph graph);
}