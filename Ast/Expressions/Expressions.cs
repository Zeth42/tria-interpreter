using Tria.Compiler.Lexer;

namespace Tria.Compiler.Ast.Expressions
{
    public class LiteralExpr : ExpressionNode
    {
        public object? Value { get; }
        public TokenType LiteralType { get; }

        public LiteralExpr(object? value, TokenType literalType, int line = 1, int column = 1) : base(line, column)
        {
            Value = value;
            LiteralType = literalType;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitLiteral(this);
    }

    public class IdentifierExpr : ExpressionNode
    {
        public string Name { get; }

        public IdentifierExpr(string name, int line = 1, int column = 1) : base(line, column)
        {
            Name = name;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitIdentifier(this);
    }

    public class BinaryExpr : ExpressionNode
    {
        public ExpressionNode Left { get; }
        public Token Op { get; }
        public ExpressionNode Right { get; }

        public BinaryExpr(ExpressionNode left, Token op, ExpressionNode right, int line = 1, int column = 1) : base(line, column)
        {
            Left = left;
            Op = op;
            Right = right;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitBinary(this);
    }

    public class UnaryExpr : ExpressionNode
    {
        public Token Op { get; }
        public ExpressionNode Operand { get; }

        public UnaryExpr(Token op, ExpressionNode operand, int line = 1, int column = 1) : base(line, column)
        {
            Op = op;
            Operand = operand;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitUnary(this);
    }

    public class PostfixExpr : ExpressionNode
    {
        public string Identifier { get; }
        public Token Op { get; }

        public PostfixExpr(string identifier, Token op, int line = 1, int column = 1) : base(line, column)
        {
            Identifier = identifier;
            Op = op;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitPostfix(this);
    }

    public class FuncCallExpr : ExpressionNode
    {
        public string Callee { get; }
        public List<ExpressionNode> Arguments { get; }

        public FuncCallExpr(string callee, List<ExpressionNode> arguments, int line = 1, int column = 1) : base(line, column)
        {
            Callee = callee;
            Arguments = arguments ?? new List<ExpressionNode>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitFuncCall(this);
    }

    public class ReadExpr : ExpressionNode
    {
        public ReadExpr(int line = 1, int column = 1) : base(line, column)
        {
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitRead(this);
    }

    public class ArrayLiteralExpr : ExpressionNode
    {
        public List<ExpressionNode> Elements { get; }

        public ArrayLiteralExpr(List<ExpressionNode> elements, int line = 1, int column = 1) : base(line, column)
        {
            Elements = elements ?? new List<ExpressionNode>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitArrayLiteral(this);
    }

    public class DictLiteralExpr : ExpressionNode
    {
        public List<(ExpressionNode Key, ExpressionNode Value)> Entries { get; }

        public DictLiteralExpr(List<(ExpressionNode Key, ExpressionNode Value)> entries, int line = 1, int column = 1) : base(line, column)
        {
            Entries = entries ?? new List<(ExpressionNode Key, ExpressionNode Value)>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitDictLiteral(this);
    }

    public class MemberAccessExpr : ExpressionNode
    {
        public ExpressionNode Target { get; }
        public string Member { get; }

        public MemberAccessExpr(ExpressionNode target, string member, int line = 1, int column = 1) : base(line, column)
        {
            Target = target;
            Member = member;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitMemberAccess(this);
    }

    public class IndexAccessExpr : ExpressionNode
    {
        public ExpressionNode Target { get; }
        public ExpressionNode Index { get; }

        public IndexAccessExpr(ExpressionNode target, ExpressionNode index, int line = 1, int column = 1) : base(line, column)
        {
            Target = target;
            Index = index;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitIndexAccess(this);
    }
}
