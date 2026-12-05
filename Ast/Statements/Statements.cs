using Tria.Compiler.Ast.Expressions;

namespace Tria.Compiler.Ast.Statements
{
    /// <summary>
    /// Base class for all statement nodes that execute an action.
    /// </summary>
    public abstract class StatementNode : AstNode
    {
        protected StatementNode(int line = 1, int column = 1) : base(line, column)
        {
        }
    }

    public class ProgramNode : StatementNode
    {
        public List<StatementNode> Statements { get; }

        public ProgramNode(List<StatementNode> statements, int line = 1, int column = 1) : base(line, column)
        {
            Statements = statements ?? new List<StatementNode>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitProgram(this);
    }

    public class VarDeclStmt : StatementNode
    {
        public string Name { get; }
        public string? TypeName { get; }
        public ExpressionNode? Initializer { get; }
        public ExpressionNode? ArraySizeExpr { get; }

        public VarDeclStmt(string name, string? typeName, ExpressionNode? initializer, ExpressionNode? arraySizeExpr = null, int line = 1, int column = 1) : base(line, column)
        {
            Name = name;
            TypeName = typeName;
            Initializer = initializer;
            ArraySizeExpr = arraySizeExpr;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitVarDecl(this);
    }

    public class ConstDeclStmt : StatementNode
    {
        public string Name { get; }
        public string? TypeName { get; }
        public ExpressionNode Initializer { get; }

        public ConstDeclStmt(string name, string? typeName, ExpressionNode initializer, int line = 1, int column = 1) : base(line, column)
        {
            Name = name;
            TypeName = typeName;
            Initializer = initializer;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitConstDecl(this);
    }

    public class AssignmentStmt : StatementNode
    {
        public ExpressionNode Target { get; }
        public ExpressionNode Value { get; }

        public AssignmentStmt(ExpressionNode target, ExpressionNode value, int line = 1, int column = 1) : base(line, column)
        {
            Target = target;
            Value = value;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitAssignment(this);
    }

    public class BlockStmt : StatementNode
    {
        public List<StatementNode> Statements { get; }

        public BlockStmt(List<StatementNode> statements, int line = 1, int column = 1) : base(line, column)
        {
            Statements = statements ?? new List<StatementNode>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitBlock(this);
    }

    /// <summary>
    /// Represents TRIA's conditional construct: ? (cond) { ... } : ? (cond) { ... } : { ... }
    /// </summary>
    public class ConditionalStmt : StatementNode
    {
        public List<(ExpressionNode Condition, BlockStmt Body)> Branches { get; }
        public BlockStmt? ElseBlock { get; }

        public ConditionalStmt(List<(ExpressionNode Condition, BlockStmt Body)> branches, BlockStmt? elseBlock, int line = 1, int column = 1) : base(line, column)
        {
            Branches = branches ?? new List<(ExpressionNode Condition, BlockStmt Body)>();
            ElseBlock = elseBlock;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitConditional(this);
    }

    /// <summary>
    /// Represents TRIA's repeat loop: repeat (cond) { ... }
    /// </summary>
    public class RepeatStmt : StatementNode
    {
        public ExpressionNode Condition { get; }
        public BlockStmt Body { get; }

        public RepeatStmt(ExpressionNode condition, BlockStmt body, int line = 1, int column = 1) : base(line, column)
        {
            Condition = condition;
            Body = body;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitRepeat(this);
    }

    /// <summary>
    /// Represents TRIA's foreach loop: foreach item in collection { ... }
    /// </summary>
    public class ForeachStmt : StatementNode
    {
        public string Iterator { get; }
        public ExpressionNode Collection { get; }
        public BlockStmt Body { get; }

        public ForeachStmt(string iterator, ExpressionNode collection, BlockStmt body, int line = 1, int column = 1) : base(line, column)
        {
            Iterator = iterator;
            Collection = collection;
            Body = body;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitForeach(this);
    }

    public record ParamGroup(List<string> Names, string TypeName);

    /// <summary>
    /// Represents TRIA's function declaration: fun Mean([a, b]: numeric) => numeric { ... }
    /// </summary>
    public class FuncDeclStmt : StatementNode
    {
        public string Name { get; }
        public List<ParamGroup> Parameters { get; }
        public string? ReturnType { get; }
        public BlockStmt Body { get; }

        public FuncDeclStmt(string name, List<ParamGroup> parameters, string? returnType, BlockStmt body, int line = 1, int column = 1) : base(line, column)
        {
            Name = name;
            Parameters = parameters ?? new List<ParamGroup>();
            ReturnType = returnType;
            Body = body;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitFuncDecl(this);
    }

    public class ReturnStmt : StatementNode
    {
        public ExpressionNode? Value { get; }

        public ReturnStmt(ExpressionNode? value, int line = 1, int column = 1) : base(line, column)
        {
            Value = value;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitReturn(this);
    }

    public class EndStmt : StatementNode
    {
        public EndStmt(int line = 1, int column = 1) : base(line, column)
        {
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitEnd(this);
    }

    public class WriteStmt : StatementNode
    {
        public List<ExpressionNode> Arguments { get; }

        public WriteStmt(List<ExpressionNode> arguments, int line = 1, int column = 1) : base(line, column)
        {
            Arguments = arguments ?? new List<ExpressionNode>();
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitWrite(this);
    }

    public class ExpressionStmt : StatementNode
    {
        public ExpressionNode Expression { get; }

        public ExpressionStmt(ExpressionNode expression, int line = 1, int column = 1) : base(line, column)
        {
            Expression = expression;
        }

        public override T Accept<T>(IAstVisitor<T> visitor) => visitor.VisitExpressionStmt(this);
    }
}
