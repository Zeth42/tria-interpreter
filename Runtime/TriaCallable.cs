using System.Collections.Generic;
using Tria.Compiler.Ast.Statements;

namespace Tria.Compiler.Runtime
{
    public interface ITriaCallable
    {
        int Arity { get; }
        object? Call(TriaInterpreter interpreter, List<object?> arguments, int line, int column);
    }

    public class TriaFunction : ITriaCallable
    {
        private readonly FuncDeclStmt _declaration;
        private readonly TriaEnvironment _closure;

        public TriaFunction(FuncDeclStmt declaration, TriaEnvironment closure)
        {
            _declaration = declaration;
            _closure = closure;
        }

        public int Arity
        {
            get
            {
                int count = 0;
                foreach (var group in _declaration.Parameters)
                {
                    count += group.Names.Count;
                }
                return count;
            }
        }

        public object? Call(TriaInterpreter interpreter, List<object?> arguments, int line, int column)
        {
            var environment = new TriaEnvironment(_closure);

            // Flatten parameter names from grouped parameters
            int argIndex = 0;
            foreach (var group in _declaration.Parameters)
            {
                foreach (var name in group.Names)
                {
                    object? argValue = argIndex < arguments.Count ? arguments[argIndex] : null;
                    environment.Define(name, argValue, isConst: false, group.TypeName);
                    argIndex++;
                }
            }

            try
            {
                interpreter.ExecuteBlock(_declaration.Body.Statements, environment);
            }
            catch (ReturnException ret)
            {
                return ret.Value;
            }

            return null;
        }

        public override string ToString() => $"<fn {_declaration.Name}>";
    }

    /// <summary>
    /// Represents a dictionary item during foreach iteration, providing '.key' and '.value' access.
    /// </summary>
    public class TriaDictEntry
    {
        public object Key { get; }
        public object? Value { get; }

        public TriaDictEntry(object key, object? value)
        {
            Key = key;
            Value = value;
        }

        public override string ToString() => Value?.ToString() ?? "null";
    }
}
