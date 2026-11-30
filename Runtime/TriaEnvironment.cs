using System;
using System.Collections.Generic;
using Tria.Compiler.Lexer;

namespace Tria.Compiler.Runtime
{
    public class TriaEnvironment
    {
        public TriaEnvironment? Enclosing { get; }
        private readonly Dictionary<string, (object? Value, bool IsConst, string? TypeName)> _values = new(StringComparer.Ordinal);
        private readonly string _fileName;
        private readonly string[] _sourceLines;

        public TriaEnvironment(TriaEnvironment? enclosing = null, string fileName = "source.tr", string[]? sourceLines = null)
        {
            Enclosing = enclosing;
            _fileName = enclosing?._fileName ?? fileName;
            _sourceLines = enclosing?._sourceLines ?? sourceLines ?? Array.Empty<string>();
        }

        public void Define(string name, object? value, bool isConst, string? typeName)
        {
            _values[name] = (value, isConst, typeName);
        }

        public void Assign(string name, object? value, int line, int column)
        {
            if (_values.TryGetValue(name, out var existing))
            {
                if (existing.IsConst)
                {
                    throw CreateRuntimeError(
                        "TRIA-R3002",
                        $"cannot reassign to constant '{name}'",
                        line,
                        column,
                        $"identifier '{name}' was declared as 'const'");
                }

                _values[name] = (value, false, existing.TypeName);
                return;
            }

            if (Enclosing != null)
            {
                Enclosing.Assign(name, value, line, column);
                return;
            }

            throw CreateRuntimeError(
                "TRIA-R3001",
                $"assignment to undefined variable '{name}'",
                line,
                column,
                $"variable '{name}' was never declared");
        }

        public object? Get(string name, int line, int column)
        {
            if (_values.TryGetValue(name, out var entry))
            {
                return entry.Value;
            }

            if (Enclosing != null)
            {
                return Enclosing.Get(name, line, column);
            }

            throw CreateRuntimeError(
                "TRIA-R3001",
                $"undefined identifier '{name}'",
                line,
                column,
                $"variable '{name}' does not exist in the current scope");
        }

        private TriaRuntimeException CreateRuntimeError(string code, string message, int line, int column, string? hint = null)
        {
            string? lineContent = (line >= 1 && line <= _sourceLines.Length)
                ? _sourceLines[line - 1]
                : null;

            var diag = new Diagnostic(
                code,
                DiagnosticSeverity.Error,
                message,
                _fileName,
                line,
                column,
                lineContent,
                hint);

            return new TriaRuntimeException(diag);
        }
    }
}
