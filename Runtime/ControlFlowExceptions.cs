using System;
using Tria.Compiler.Lexer;

namespace Tria.Compiler.Runtime
{
    public class ReturnException : Exception
    {
        public object? Value { get; }

        public ReturnException(object? value)
        {
            Value = value;
        }
    }

    public class EndException : Exception
    {
    }

    public class TriaRuntimeException : Exception
    {
        public Diagnostic Diagnostic { get; }

        public TriaRuntimeException(Diagnostic diagnostic) : base(diagnostic.Message)
        {
            Diagnostic = diagnostic;
        }
    }
}
