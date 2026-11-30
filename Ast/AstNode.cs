namespace Tria.Compiler.Ast
{
    /// <summary>
    /// Base class for all nodes in the TRIA Abstract Syntax Tree (AST).
    /// </summary>
    public abstract class AstNode
    {
        public int Line { get; init; }
        public int Column { get; init; }

        protected AstNode(int line = 1, int column = 1)
        {
            Line = line;
            Column = column;
        }

        public abstract T Accept<T>(IAstVisitor<T> visitor);
    }
}
