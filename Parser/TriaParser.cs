using System;
using System.Collections.Generic;
using Tria.Compiler.Ast;
using Tria.Compiler.Ast.Expressions;
using Tria.Compiler.Ast.Statements;
using Tria.Compiler.Lexer;

namespace Tria.Compiler.Parser
{
    /// <summary>
    /// Recursive descent parser for the TRIA language (.tr) based on validated EBNF grammar.
    /// Converts a sequence of Tokens into an Abstract Syntax Tree (ProgramNode).
    /// </summary>
    public class TriaParser
    {
        private readonly List<Token> _tokens;
        private readonly string _fileName;
        private readonly string[] _sourceLines;
        private readonly List<Diagnostic> _diagnostics = new();
        private int _current = 0;
        private ExpressionNode? _lastArraySizeExpr;

        public TriaParser(List<Token> tokens, string fileName, string source)
        {
            _tokens = tokens ?? new List<Token>();
            _fileName = fileName;
            _sourceLines = (source ?? string.Empty).Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        }

        public (ProgramNode? Program, List<Diagnostic> Diagnostics) Parse()
        {
            var statements = new List<StatementNode>();

            while (!IsAtEnd())
            {
                try
                {
                    var stmt = ParseStatement();
                    if (stmt != null)
                    {
                        statements.Add(stmt);
                    }
                }
                catch (ParseException)
                {
                    Synchronize();
                }
            }

            var program = new ProgramNode(statements);
            return (program, _diagnostics);
        }

        // ==========================================================
        // STATEMENTS
        // ==========================================================

        private StatementNode? ParseStatement()
        {
            if (Match(TokenType.Var)) return ParseVarDecl();
            if (Match(TokenType.Const)) return ParseConstDecl();
            if (Match(TokenType.Fun)) return ParseFuncDecl();
            if (Match(TokenType.Question)) return ParseConditional();
            if (Match(TokenType.Repeat)) return ParseRepeat();
            if (Match(TokenType.Foreach)) return ParseForeach();
            if (Match(TokenType.Return)) return ParseReturn();
            if (Match(TokenType.End)) return ParseEnd();
            if (Match(TokenType.Write)) return ParseWrite();
            if (Check(TokenType.LeftBrace)) return ParseBlock();

            return ParseExpressionOrAssignmentStatement();
        }

        private StatementNode ParseVarDecl()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Token nameToken = Consume(TokenType.Identifier, "expected identifier after 'var'");
            Consume(TokenType.Colon, "expected ':' after variable name");

            _lastArraySizeExpr = null;
            string typeName = ParseTypeName();
            ExpressionNode? arraySizeExpr = _lastArraySizeExpr;

            ExpressionNode? initializer = null;
            if (Match(TokenType.Equal))
            {
                initializer = ParseExpression();
            }

            Consume(TokenType.Semicolon, "expected ';' after variable declaration");
            return new VarDeclStmt(nameToken.Lexeme, typeName, initializer, arraySizeExpr, line, col);
        }

        private StatementNode ParseConstDecl()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Token nameToken = Consume(TokenType.Identifier, "expected identifier after 'const'");
            Consume(TokenType.Colon, "expected ':' after constant name");
            string typeName = ParseTypeName();

            Consume(TokenType.Equal, "expected '=' in constant declaration; constants must be initialized");
            ExpressionNode initializer = ParseExpression();

            Consume(TokenType.Semicolon, "expected ';' after constant declaration");
            return new ConstDeclStmt(nameToken.Lexeme, typeName, initializer, line, col);
        }

        private string ParseTypeName()
        {
            string baseType;
            if (Match(TokenType.Int)) baseType = "int";
            else if (Match(TokenType.StringType)) baseType = "string";
            else if (Match(TokenType.Numeric)) baseType = "numeric";
            else if (Match(TokenType.Bool)) baseType = "bool";
            else if (Match(TokenType.Dict))
            {
                Consume(TokenType.LeftParen, "expected '(' after 'dict'");
                string keyType = ParseTypeName();
                Consume(TokenType.Comma, "expected ',' between dict key and value types");
                string valType = ParseTypeName();
                Consume(TokenType.RightParen, "expected ')' after dict types");
                return $"dict({keyType},{valType})";
            }
            else if (Check(TokenType.Identifier))
            {
                baseType = Advance().Lexeme;
            }
            else
            {
                throw Error(Peek(), "expected type name ('int', 'string', 'numeric', 'bool', or 'dict')");
            }

            // Check for array syntax: type[] or type[size]
            if (Match(TokenType.LeftBracket))
            {
                if (!Check(TokenType.RightBracket))
                {
                    _lastArraySizeExpr = ParseExpression();
                }
                Consume(TokenType.RightBracket, "expected ']' after array type/size");
                baseType += "[]";
            }

            return baseType;
        }

        private StatementNode ParseFuncDecl()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Token nameToken = Consume(TokenType.Identifier, "expected function name after 'fun'");
            Consume(TokenType.LeftParen, "expected '(' after function name");

            var paramGroups = new List<ParamGroup>();
            if (!Check(TokenType.RightParen))
            {
                do
                {
                    paramGroups.Add(ParseParamGroup());
                } while (Match(TokenType.Comma));
            }

            Consume(TokenType.RightParen, "expected ')' after parameters");

            string? returnType = null;
            if (Match(TokenType.Arrow))
            {
                returnType = ParseTypeName();
            }

            BlockStmt body = ParseBlock();
            return new FuncDeclStmt(nameToken.Lexeme, paramGroups, returnType, body, line, col);
        }

        private ParamGroup ParseParamGroup()
        {
            var names = new List<string>();

            if (Match(TokenType.LeftBracket))
            {
                // Grouped parameters: [val1, val2]: type
                do
                {
                    Token id = Consume(TokenType.Identifier, "expected parameter name inside '[]'");
                    names.Add(id.Lexeme);
                } while (Match(TokenType.Comma));

                Consume(TokenType.RightBracket, "expected ']' after parameter list");
            }
            else
            {
                // Single parameter: val1: type
                Token id = Consume(TokenType.Identifier, "expected parameter name");
                names.Add(id.Lexeme);
            }

            Consume(TokenType.Colon, "expected ':' after parameter name(s)");
            string typeName = ParseTypeName();

            return new ParamGroup(names, typeName);
        }

        private StatementNode ParseConditional()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            var branches = new List<(ExpressionNode Condition, BlockStmt Body)>();

            // First if branch: ? (cond) { ... }
            Consume(TokenType.LeftParen, "expected '(' after '?' in conditional");
            ExpressionNode condition = ParseExpression();
            Consume(TokenType.RightParen, "expected ')' after condition");
            BlockStmt body = ParseBlock();
            branches.Add((condition, body));

            BlockStmt? elseBlock = null;

            // Handle else-if branches: : ? (cond) { ... }
            while (Match(TokenType.Colon))
            {
                if (Match(TokenType.Question))
                {
                    Consume(TokenType.LeftParen, "expected '(' after '?' in else-if branch");
                    ExpressionNode elseIfCond = ParseExpression();
                    Consume(TokenType.RightParen, "expected ')' after condition");
                    BlockStmt elseIfBody = ParseBlock();
                    branches.Add((elseIfCond, elseIfBody));
                }
                else
                {
                    // Default else branch: : { ... }
                    elseBlock = ParseBlock();
                    break;
                }
            }

            return new ConditionalStmt(branches, elseBlock, line, col);
        }

        private StatementNode ParseRepeat()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Consume(TokenType.LeftParen, "expected '(' after 'repeat'");
            ExpressionNode condition = ParseExpression();
            Consume(TokenType.RightParen, "expected ')' after repeat condition");
            BlockStmt body = ParseBlock();

            return new RepeatStmt(condition, body, line, col);
        }

        private StatementNode ParseForeach()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Token iteratorToken = Consume(TokenType.Identifier, "expected iterator variable name after 'foreach'");
            Consume(TokenType.In, "expected 'in' after iterator variable in foreach");
            ExpressionNode collection = ParseExpression();
            BlockStmt body = ParseBlock();

            return new ForeachStmt(iteratorToken.Lexeme, collection, body, line, col);
        }

        private StatementNode ParseReturn()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            ExpressionNode? value = null;
            if (!Check(TokenType.Semicolon))
            {
                value = ParseExpression();
            }

            Consume(TokenType.Semicolon, "expected ';' after return statement");
            return new ReturnStmt(value, line, col);
        }

        private StatementNode ParseEnd()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Consume(TokenType.Semicolon, "expected ';' after 'end'");
            return new EndStmt(line, col);
        }

        private StatementNode ParseWrite()
        {
            int line = Previous().Line;
            int col = Previous().Column;

            Consume(TokenType.LeftParen, "expected '(' after 'write'");
            var args = new List<ExpressionNode>();

            if (!Check(TokenType.RightParen))
            {
                do
                {
                    args.Add(ParseExpression());
                } while (Match(TokenType.Comma));
            }

            Consume(TokenType.RightParen, "expected ')' after write arguments");
            Consume(TokenType.Semicolon, "expected ';' after write call");
            return new WriteStmt(args, line, col);
        }

        private BlockStmt ParseBlock()
        {
            int line = Peek().Line;
            int col = Peek().Column;

            Consume(TokenType.LeftBrace, "expected '{' to start block");
            var stmts = new List<StatementNode>();

            while (!Check(TokenType.RightBrace) && !IsAtEnd())
            {
                var stmt = ParseStatement();
                if (stmt != null)
                {
                    stmts.Add(stmt);
                }
            }

            Consume(TokenType.RightBrace, "expected '}' to close block");
            return new BlockStmt(stmts, line, col);
        }

        private StatementNode ParseExpressionOrAssignmentStatement()
        {
            int line = Peek().Line;
            int col = Peek().Column;

            ExpressionNode expr = ParseExpression();

            if (Match(TokenType.Equal))
            {
                ExpressionNode value = ParseExpression();
                Consume(TokenType.Semicolon, "expected ';' after assignment");
                return new AssignmentStmt(expr, value, line, col);
            }

            Consume(TokenType.Semicolon, "expected ';' after expression");
            return new ExpressionStmt(expr, line, col);
        }

        // ==========================================================
        // EXPRESSIONS & OPERATOR PRECEDENCE HIERARCHY (10 LEVELS)
        // ==========================================================

        public ExpressionNode ParseExpression()
        {
            return ParseLogicalOr();
        }

        // Level 9: Logical OR (||)
        private ExpressionNode ParseLogicalOr()
        {
            ExpressionNode expr = ParseLogicalAnd();

            while (Match(TokenType.Or))
            {
                Token op = Previous();
                ExpressionNode right = ParseLogicalAnd();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 8: Logical AND (&&)
        private ExpressionNode ParseLogicalAnd()
        {
            ExpressionNode expr = ParseEquality();

            while (Match(TokenType.And))
            {
                Token op = Previous();
                ExpressionNode right = ParseEquality();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 7: Equality (==, !=)
        private ExpressionNode ParseEquality()
        {
            ExpressionNode expr = ParseRelational();

            while (Match(TokenType.EqualEqual, TokenType.BangEqual))
            {
                Token op = Previous();
                ExpressionNode right = ParseRelational();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 6: Relational (<, <=, >, >=)
        private ExpressionNode ParseRelational()
        {
            ExpressionNode expr = ParseAdditive();

            while (Match(TokenType.Less, TokenType.LessEqual, TokenType.Greater, TokenType.GreaterEqual))
            {
                Token op = Previous();
                ExpressionNode right = ParseAdditive();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 5: Additive (+, -)
        private ExpressionNode ParseAdditive()
        {
            ExpressionNode expr = ParseMultiplicative();

            while (Match(TokenType.Plus, TokenType.Minus))
            {
                Token op = Previous();
                ExpressionNode right = ParseMultiplicative();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 4: Multiplicative (*, /, %%)
        private ExpressionNode ParseMultiplicative()
        {
            ExpressionNode expr = ParsePower();

            while (Match(TokenType.Multiply, TokenType.Divide, TokenType.Modulo))
            {
                Token op = Previous();
                ExpressionNode right = ParsePower();
                expr = new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 3: Power (**) - Right Associative!
        private ExpressionNode ParsePower()
        {
            ExpressionNode expr = ParseUnary();

            if (Match(TokenType.Power))
            {
                Token op = Previous();
                ExpressionNode right = ParsePower(); // Recursion on right creates right-associativity
                return new BinaryExpr(expr, op, right, op.Line, op.Column);
            }

            return expr;
        }

        // Level 2: Unary (!, -)
        private ExpressionNode ParseUnary()
        {
            if (Match(TokenType.Bang, TokenType.Minus))
            {
                Token op = Previous();
                ExpressionNode right = ParseUnary();
                return new UnaryExpr(op, right, op.Line, op.Column);
            }

            return ParseCallAndAccess();
        }

        // Level 1: Postfix (++), Member Access (.key), Index Access ([index]), Call (args)
        private ExpressionNode ParseCallAndAccess()
        {
            ExpressionNode expr = ParsePrimary();

            while (true)
            {
                if (Match(TokenType.Increment))
                {
                    // Postfix ++: must be on an identifier
                    if (expr is IdentifierExpr idExpr)
                    {
                        expr = new PostfixExpr(idExpr.Name, Previous(), expr.Line, expr.Column);
                    }
                    else
                    {
                        throw Error(Previous(), "operator '++' can only be applied to a variable identifier");
                    }
                }
                else if (Match(TokenType.Dot))
                {
                    Token member = Consume(TokenType.Identifier, "expected property or member name after '.'");
                    expr = new MemberAccessExpr(expr, member.Lexeme, expr.Line, expr.Column);
                }
                else if (Match(TokenType.LeftBracket))
                {
                    ExpressionNode index = ParseExpression();
                    Consume(TokenType.RightBracket, "expected ']' after index expression");
                    expr = new IndexAccessExpr(expr, index, expr.Line, expr.Column);
                }
                else if (Match(TokenType.LeftParen))
                {
                    // Function call: target(arg1, arg2)
                    var args = new List<ExpressionNode>();
                    if (!Check(TokenType.RightParen))
                    {
                        do
                        {
                            args.Add(ParseExpression());
                        } while (Match(TokenType.Comma));
                    }
                    Consume(TokenType.RightParen, "expected ')' after argument list");

                    if (expr is IdentifierExpr calleeId)
                    {
                        expr = new FuncCallExpr(calleeId.Name, args, expr.Line, expr.Column);
                    }
                    else
                    {
                        throw Error(Previous(), "only named functions can be called");
                    }
                }
                else
                {
                    break;
                }
            }

            return expr;
        }

        // Primary Literals & Grouping
        private ExpressionNode ParsePrimary()
        {
            if (Match(TokenType.Number, TokenType.String, TokenType.True, TokenType.False))
            {
                Token t = Previous();
                return new LiteralExpr(t.Literal, t.Type, t.Line, t.Column);
            }

            if (Match(TokenType.Read))
            {
                Token t = Previous();
                Consume(TokenType.LeftParen, "expected '(' after 'read'");
                Consume(TokenType.RightParen, "expected ')' after '(' in read() call");
                return new ReadExpr(t.Line, t.Column);
            }

            if (Match(TokenType.Identifier))
            {
                Token t = Previous();
                return new IdentifierExpr(t.Lexeme, t.Line, t.Column);
            }

            // Grouping: ( expr )
            if (Match(TokenType.LeftParen))
            {
                int line = Previous().Line;
                int col = Previous().Column;
                ExpressionNode expr = ParseExpression();
                Consume(TokenType.RightParen, "expected ')' after grouping expression");
                return expr;
            }

            // Array literal: [ expr, expr ]
            if (Match(TokenType.LeftBracket))
            {
                int line = Previous().Line;
                int col = Previous().Column;
                var elements = new List<ExpressionNode>();

                if (!Check(TokenType.RightBracket))
                {
                    do
                    {
                        elements.Add(ParseExpression());
                    } while (Match(TokenType.Comma));
                }

                Consume(TokenType.RightBracket, "expected ']' after array elements");
                return new ArrayLiteralExpr(elements, line, col);
            }

            // Dict literal: { key: value, ... }
            if (Match(TokenType.LeftBrace))
            {
                int line = Previous().Line;
                int col = Previous().Column;
                var entries = new List<(ExpressionNode Key, ExpressionNode Value)>();

                if (!Check(TokenType.RightBrace))
                {
                    do
                    {
                        ExpressionNode key = ParseExpression();
                        Consume(TokenType.Colon, "expected ':' between dictionary key and value");
                        ExpressionNode val = ParseExpression();
                        entries.Add((key, val));
                    } while (Match(TokenType.Comma));
                }

                Consume(TokenType.RightBrace, "expected '}' after dictionary entries");
                return new DictLiteralExpr(entries, line, col);
            }

            throw Error(Peek(), $"unexpected token '{Peek().Lexeme}' in expression");
        }

        // ==========================================================
        // TOKEN HELPER METHODS
        // ==========================================================

        private bool Match(params TokenType[] types)
        {
            foreach (var type in types)
            {
                if (Check(type))
                {
                    Advance();
                    return true;
                }
            }
            return false;
        }

        private bool Check(TokenType type)
        {
            if (IsAtEnd()) return false;
            return Peek().Type == type;
        }

        private Token Advance()
        {
            if (!IsAtEnd()) _current++;
            return Previous();
        }

        private bool IsAtEnd() => Peek().Type == TokenType.EndOfFile;

        private Token Peek() => _tokens[_current];

        private Token Previous() => _tokens[_current - 1];

        private Token Consume(TokenType type, string message)
        {
            if (Check(type)) return Advance();
            throw Error(Peek(), message);
        }

        private ParseException Error(Token token, string message)
        {
            string? lineContent = (token.Line >= 1 && token.Line <= _sourceLines.Length)
                ? _sourceLines[token.Line - 1]
                : null;

            _diagnostics.Add(new Diagnostic(
                "TRIA-P2001",
                DiagnosticSeverity.Error,
                message,
                _fileName,
                token.Line,
                token.Column,
                lineContent,
                $"syntax error near '{token.Lexeme}'"));

            return new ParseException();
        }

        private void Synchronize()
        {
            Advance();

            while (!IsAtEnd())
            {
                if (Previous().Type == TokenType.Semicolon) return;

                switch (Peek().Type)
                {
                    case TokenType.Var:
                    case TokenType.Const:
                    case TokenType.Fun:
                    case TokenType.Question:
                    case TokenType.Repeat:
                    case TokenType.Foreach:
                    case TokenType.Return:
                    case TokenType.Write:
                        return;
                }

                Advance();
            }
        }

        private class ParseException : Exception { }
    }
}
