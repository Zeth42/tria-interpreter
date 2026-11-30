using Tria.Compiler.Ast.Expressions;
using Tria.Compiler.Ast.Statements;

namespace Tria.Compiler.Ast
{
    public interface IAstVisitor<out T>
    {
        // Program & Statements
        T VisitProgram(ProgramNode node);
        T VisitVarDecl(VarDeclStmt node);
        T VisitConstDecl(ConstDeclStmt node);
        T VisitAssignment(AssignmentStmt node);
        T VisitBlock(BlockStmt node);
        T VisitConditional(ConditionalStmt node);
        T VisitRepeat(RepeatStmt node);
        T VisitForeach(ForeachStmt node);
        T VisitFuncDecl(FuncDeclStmt node);
        T VisitReturn(ReturnStmt node);
        T VisitEnd(EndStmt node);
        T VisitWrite(WriteStmt node);
        T VisitExpressionStmt(ExpressionStmt node);

        // Expressions
        T VisitLiteral(LiteralExpr node);
        T VisitIdentifier(IdentifierExpr node);
        T VisitBinary(BinaryExpr node);
        T VisitUnary(UnaryExpr node);
        T VisitPostfix(PostfixExpr node);
        T VisitFuncCall(FuncCallExpr node);
        T VisitRead(ReadExpr node);
        T VisitArrayLiteral(ArrayLiteralExpr node);
        T VisitDictLiteral(DictLiteralExpr node);
        T VisitMemberAccess(MemberAccessExpr node);
        T VisitIndexAccess(IndexAccessExpr node);
    }
}
