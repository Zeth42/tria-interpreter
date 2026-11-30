namespace Tria.Compiler.Ast.Expressions
{
    /// <summary>
    /// Base class for all expression nodes that evaluate to a value.
    /// </summary>
    public abstract class ExpressionNode : AstNode
    {
        protected ExpressionNode(int line = 1, int column = 1) : base(line, column)
        {
        }
    }
}
