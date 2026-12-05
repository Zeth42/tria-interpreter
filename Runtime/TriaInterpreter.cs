using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Tria.Compiler.Ast;
using Tria.Compiler.Ast.Expressions;
using Tria.Compiler.Ast.Statements;
using Tria.Compiler.Lexer;

namespace Tria.Compiler.Runtime
{
    /// <summary>
    /// Tree-Walking Interpreter that evaluates the TRIA AST using the Visitor pattern.
    /// Executes code directly by walking the abstract syntax nodes.
    /// </summary>
    public class TriaInterpreter : IAstVisitor<object?>
    {
        private TriaEnvironment _environment;
        private readonly string _fileName;
        private readonly string[] _sourceLines;
        private readonly List<Diagnostic> _diagnostics = new();

        public TriaInterpreter(string fileName, string source)
        {
            _fileName = fileName;
            _sourceLines = (source ?? string.Empty).Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            _environment = new TriaEnvironment(null, _fileName, _sourceLines);
        }

        public (bool Success, List<Diagnostic> Diagnostics) Interpret(ProgramNode program)
        {
            try
            {
                Execute(program);
                return (true, _diagnostics);
            }
            catch (TriaRuntimeException ex)
            {
                _diagnostics.Add(ex.Diagnostic);
                return (false, _diagnostics);
            }
            catch (Exception ex)
            {
                _diagnostics.Add(new Diagnostic(
                    "TRIA-R9999",
                    DiagnosticSeverity.Error,
                    $"internal execution error: {ex.Message}",
                    _fileName,
                    1,
                    1));
                return (false, _diagnostics);
            }
        }

        public void Execute(StatementNode statement) => statement.Accept(this);
        public object? Evaluate(ExpressionNode expression) => expression.Accept(this);

        public void ExecuteBlock(List<StatementNode> statements, TriaEnvironment environment)
        {
            TriaEnvironment previous = _environment;
            try
            {
                _environment = environment;
                foreach (var statement in statements)
                {
                    Execute(statement);
                }
            }
            finally
            {
                _environment = previous;
            }
        }

        // ==========================================================
        // STATEMENTS VISITOR IMPLEMENTATION
        // ==========================================================

        public object? VisitProgram(ProgramNode node)
        {
            foreach (var stmt in node.Statements)
            {
                Execute(stmt);
            }
            return null;
        }

        public object? VisitVarDecl(VarDeclStmt node)
        {
            object? value = null;
            if (node.Initializer != null)
            {
                value = Evaluate(node.Initializer);
            }
            else if (node.ArraySizeExpr != null)
            {
                object? sizeVal = Evaluate(node.ArraySizeExpr);
                if (sizeVal is double dSize)
                {
                    int size = (int)dSize;
                    var list = new List<object?>();
                    for (int i = 0; i < size; i++)
                    {
                        list.Add(0.0);
                    }
                    value = list;
                }
            }

            _environment.Define(node.Name, value, isConst: false, node.TypeName);
            return null;
        }

        public object? VisitConstDecl(ConstDeclStmt node)
        {
            object? value = Evaluate(node.Initializer);
            _environment.Define(node.Name, value, isConst: true, node.TypeName);
            return null;
        }

        public object? VisitAssignment(AssignmentStmt node)
        {
            object? value = Evaluate(node.Value);

            if (node.Target is IdentifierExpr idExpr)
            {
                _environment.Assign(idExpr.Name, value, node.Line, node.Column);
                return value;
            }

            if (node.Target is IndexAccessExpr indexExpr)
            {
                object? targetObj = Evaluate(indexExpr.Target);
                object? indexKey = Evaluate(indexExpr.Index);

                if (targetObj is List<object?> list && indexKey is double numIdx)
                {
                    int i = (int)numIdx;
                    if (i < 0 || i >= list.Count)
                    {
                        throw RuntimeError("TRIA-R3004", $"index {i} is out of array bounds [0..{list.Count - 1}]", node.Line, node.Column);
                    }
                    list[i] = value;
                    return value;
                }

                if (targetObj is Dictionary<object, object?> dict && indexKey != null)
                {
                    dict[indexKey] = value;
                    return value;
                }

                throw RuntimeError("TRIA-R3005", "cannot index assign on non-collection target", node.Line, node.Column);
            }

            throw RuntimeError("TRIA-R3001", "invalid assignment target", node.Line, node.Column);
        }

        public object? VisitBlock(BlockStmt node)
        {
            ExecuteBlock(node.Statements, new TriaEnvironment(_environment, _fileName, _sourceLines));
            return null;
        }

        public object? VisitConditional(ConditionalStmt node)
        {
            foreach (var branch in node.Branches)
            {
                if (IsTruthy(Evaluate(branch.Condition)))
                {
                    Execute(branch.Body);
                    return null;
                }
            }

            if (node.ElseBlock != null)
            {
                Execute(node.ElseBlock);
            }

            return null;
        }

        public object? VisitRepeat(RepeatStmt node)
        {
            while (IsTruthy(Evaluate(node.Condition)))
            {
                try
                {
                    Execute(node.Body);
                }
                catch (EndException)
                {
                    break;
                }
            }
            return null;
        }

        public object? VisitForeach(ForeachStmt node)
        {
            object? collection = Evaluate(node.Collection);

            if (collection is List<object?> list)
            {
                foreach (var item in list)
                {
                    var loopEnv = new TriaEnvironment(_environment, _fileName, _sourceLines);
                    loopEnv.Define(node.Iterator, item, isConst: false, null);

                    try
                    {
                        ExecuteBlock(node.Body.Statements, loopEnv);
                    }
                    catch (EndException)
                    {
                        break;
                    }
                }
            }
            else if (collection is Dictionary<object, object?> dict)
            {
                foreach (var kvp in dict)
                {
                    var entry = new TriaDictEntry(kvp.Key, kvp.Value);
                    var loopEnv = new TriaEnvironment(_environment, _fileName, _sourceLines);
                    loopEnv.Define(node.Iterator, entry, isConst: false, null);

                    try
                    {
                        ExecuteBlock(node.Body.Statements, loopEnv);
                    }
                    catch (EndException)
                    {
                        break;
                    }
                }
            }
            else
            {
                throw RuntimeError("TRIA-R3006", "foreach requires an iterable collection (array or dict)", node.Line, node.Column);
            }

            return null;
        }

        public object? VisitFuncDecl(FuncDeclStmt node)
        {
            var function = new TriaFunction(node, _environment);
            _environment.Define(node.Name, function, isConst: false, null);
            return null;
        }

        public object? VisitReturn(ReturnStmt node)
        {
            object? value = null;
            if (node.Value != null)
            {
                value = Evaluate(node.Value);
            }

            throw new ReturnException(value);
        }

        public object? VisitEnd(EndStmt node)
        {
            throw new EndException();
        }

        public object? VisitWrite(WriteStmt node)
        {
            var outputs = new List<string>();

            foreach (var arg in node.Arguments)
            {
                object? val = Evaluate(arg);
                string text = Stringify(val);

                // TRIA String Interpolation: replaces "{variable}" with its scope value!
                text = Interpolate(text);
                outputs.Add(text);
            }

            Console.WriteLine(string.Join(" ", outputs));
            return null;
        }

        public object? VisitExpressionStmt(ExpressionStmt node)
        {
            Evaluate(node.Expression);
            return null;
        }

        // ==========================================================
        // EXPRESSIONS VISITOR IMPLEMENTATION
        // ==========================================================

        public object? VisitLiteral(LiteralExpr node) => node.Value;

        public object? VisitIdentifier(IdentifierExpr node) =>
            _environment.Get(node.Name, node.Line, node.Column);

        public object? VisitBinary(BinaryExpr node)
        {
            object? left = Evaluate(node.Left);

            // Short-circuit evaluation for logical operators
            if (node.Op.Type == TokenType.And)
            {
                return IsTruthy(left) && IsTruthy(Evaluate(node.Right));
            }
            if (node.Op.Type == TokenType.Or)
            {
                return IsTruthy(left) || IsTruthy(Evaluate(node.Right));
            }

            object? right = Evaluate(node.Right);

            switch (node.Op.Type)
            {
                // Arithmetic
                case TokenType.Plus:
                    if (left is double lNum && right is double rNum) return lNum + rNum;
                    if (left is string || right is string) return Stringify(left) + Stringify(right);
                    throw RuntimeError("TRIA-R3007", "operands for '+' must be numbers or strings", node.Line, node.Column);

                case TokenType.Minus:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! - (double)right!;

                case TokenType.Multiply:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! * (double)right!;

                case TokenType.Divide:
                    CheckNumberOperands(node.Op, left, right);
                    if ((double)right! == 0)
                    {
                        throw RuntimeError("TRIA-R3003", "division by zero is undefined", node.Line, node.Column, "ensure divisor is non-zero");
                    }
                    return (double)left! / (double)right!;

                case TokenType.Modulo:
                    CheckNumberOperands(node.Op, left, right);
                    if ((double)right! == 0)
                    {
                        throw RuntimeError("TRIA-R3003", "modulo by zero is undefined", node.Line, node.Column);
                    }
                    return (double)left! % (double)right!;

                case TokenType.Power:
                    CheckNumberOperands(node.Op, left, right);
                    return Math.Pow((double)left!, (double)right!);

                // Relational
                case TokenType.Greater:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! > (double)right!;

                case TokenType.GreaterEqual:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! >= (double)right!;

                case TokenType.Less:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! < (double)right!;

                case TokenType.LessEqual:
                    CheckNumberOperands(node.Op, left, right);
                    return (double)left! <= (double)right!;

                // Equality
                case TokenType.EqualEqual:
                    return IsEqual(left, right);

                case TokenType.BangEqual:
                    return !IsEqual(left, right);
            }

            return null;
        }

        public object? VisitUnary(UnaryExpr node)
        {
            object? right = Evaluate(node.Operand);

            switch (node.Op.Type)
            {
                case TokenType.Bang:
                    return !IsTruthy(right);

                case TokenType.Minus:
                    if (right is double num) return -num;
                    throw RuntimeError("TRIA-R3007", "operand for '-' must be a number", node.Line, node.Column);
            }

            return null;
        }

        public object? VisitPostfix(PostfixExpr node)
        {
            object? currentVal = _environment.Get(node.Identifier, node.Line, node.Column);
            if (currentVal is double num)
            {
                _environment.Assign(node.Identifier, num + 1, node.Line, node.Column);
                return num; // Return old value (postfix semantics)
            }

            throw RuntimeError("TRIA-R3007", $"cannot apply '++' to non-numeric variable '{node.Identifier}'", node.Line, node.Column);
        }

        public object? VisitFuncCall(FuncCallExpr node)
        {
            object? callee = _environment.Get(node.Callee, node.Line, node.Column);

            if (callee is not ITriaCallable function)
            {
                throw RuntimeError("TRIA-R3008", $"can only call functions, '{node.Callee}' is not callable", node.Line, node.Column);
            }

            var arguments = new List<object?>();
            foreach (var arg in node.Arguments)
            {
                arguments.Add(Evaluate(arg));
            }

            if (arguments.Count != function.Arity)
            {
                throw RuntimeError("TRIA-R3009", $"function '{node.Callee}' expected {function.Arity} arguments, but got {arguments.Count}", node.Line, node.Column);
            }

            return function.Call(this, arguments, node.Line, node.Column);
        }

        public object? VisitRead(ReadExpr node)
        {
            string? line = Console.ReadLine();
            if (line == null) return string.Empty;
            if (double.TryParse(line.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out double num))
            {
                return num;
            }
            return line;
        }

        public object? VisitArrayLiteral(ArrayLiteralExpr node)
        {
            var list = new List<object?>();
            foreach (var el in node.Elements)
            {
                list.Add(Evaluate(el));
            }
            return list;
        }

        public object? VisitDictLiteral(DictLiteralExpr node)
        {
            var dict = new Dictionary<object, object?>();
            foreach (var (keyExpr, valExpr) in node.Entries)
            {
                object? key = Evaluate(keyExpr);
                object? val = Evaluate(valExpr);
                if (key != null)
                {
                    dict[key] = val;
                }
            }
            return dict;
        }

        public object? VisitMemberAccess(MemberAccessExpr node)
        {
            object? target = Evaluate(node.Target);

            if (target is TriaDictEntry entry)
            {
                if (node.Member.Equals("key", StringComparison.OrdinalIgnoreCase)) return entry.Key;
                if (node.Member.Equals("value", StringComparison.OrdinalIgnoreCase)) return entry.Value;
            }

            if (target is List<object?> list)
            {
                if (node.Member.Equals("length", StringComparison.OrdinalIgnoreCase) || node.Member.Equals("count", StringComparison.OrdinalIgnoreCase))
                    return (double)list.Count;
            }

            if (target is string str)
            {
                if (node.Member.Equals("length", StringComparison.OrdinalIgnoreCase))
                    return (double)str.Length;
            }

            throw RuntimeError("TRIA-R3010", $"property '.{node.Member}' does not exist on target", node.Line, node.Column);
        }

        public object? VisitIndexAccess(IndexAccessExpr node)
        {
            object? target = Evaluate(node.Target);
            object? index = Evaluate(node.Index);

            if (target is List<object?> list && index is double numIdx)
            {
                int i = (int)numIdx;
                if (i < 0 || i >= list.Count)
                {
                    throw RuntimeError("TRIA-R3004", $"index {i} out of bounds [0..{list.Count - 1}]", node.Line, node.Column);
                }
                return list[i];
            }

            if (target is Dictionary<object, object?> dict && index != null)
            {
                if (dict.TryGetValue(index, out var val))
                {
                    return val;
                }
                throw RuntimeError("TRIA-R3011", $"key '{index}' was not found in dictionary", node.Line, node.Column);
            }

            throw RuntimeError("TRIA-R3005", "cannot index non-collection target", node.Line, node.Column);
        }

        // ==========================================================
        // HELPERS AND INTERPOLATION
        // ==========================================================

        private string Interpolate(string text)
        {
            // Matches {identifier} or {self.prop}
            return Regex.Replace(text, @"\{([a-zA-Z_][a-zA-Z0-9_\.]*)\}", match =>
            {
                string id = match.Groups[1].Value;
                try
                {
                    if (id.Contains('.'))
                    {
                        var parts = id.Split('.');
                        object? obj = _environment.Get(parts[0], 1, 1);
                        if (obj is TriaDictEntry entry && parts[1].Equals("key", StringComparison.OrdinalIgnoreCase))
                        {
                            return Stringify(entry.Key);
                        }
                    }

                    object? val = _environment.Get(id, 1, 1);
                    return Stringify(val);
                }
                catch
                {
                    return match.Value; // Leave untouched if unresolved
                }
            });
        }

        private static bool IsTruthy(object? value)
        {
            if (value == null) return false;
            if (value is bool b) return b;
            if (value is double d) return d != 0;
            if (value is string s) return s.Length > 0;
            return true;
        }

        private static bool IsEqual(object? a, object? b)
        {
            if (a == null && b == null) return true;
            if (a == null) return false;
            return a.Equals(b);
        }

        private static void CheckNumberOperands(Token op, object? left, object? right)
        {
            if (left is double && right is double) return;
            throw new TriaRuntimeException(new Diagnostic(
                "TRIA-R3007",
                DiagnosticSeverity.Error,
                $"operands for '{op.Lexeme}' must be numbers",
                op.Lexeme,
                op.Line,
                op.Column));
        }

        private static string Stringify(object? value)
        {
            if (value == null) return "null";
            if (value is TriaDictEntry entry) return Stringify(entry.Value);
            if (value is bool b) return b ? "true" : "false";
            if (value is double d)
            {
                // If it's a whole integer (like 64.0), print without decimal point
                if (Math.Abs(d % 1) <= double.Epsilon * 100)
                {
                    return ((long)d).ToString(CultureInfo.InvariantCulture);
                }
                return d.ToString(CultureInfo.InvariantCulture);
            }
            return value.ToString() ?? "null";
        }

        private TriaRuntimeException RuntimeError(string code, string message, int line, int column, string? hint = null)
        {
            string? lineContent = (line >= 1 && line <= _sourceLines.Length)
                ? _sourceLines[line - 1]
                : null;

            return new TriaRuntimeException(new Diagnostic(
                code,
                DiagnosticSeverity.Error,
                message,
                _fileName,
                line,
                column,
                lineContent,
                hint));
        }
    }
}
