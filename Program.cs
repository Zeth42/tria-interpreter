using System;
using System.IO;
using System.Text;
using Tria.Compiler.Lexer;
using Tria.Compiler.Parser;
using Tria.Compiler.Runtime;

namespace Tria.Compiler
{
    internal class Program
    {
        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            string command = "run";
            string? filePath = null;

            if (args.Length == 0)
            {
                PrintBanner();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("Commands:");
                Console.ResetColor();
                Console.WriteLine("  run <file.tr>     Execute a TRIA source file (default)");
                Console.WriteLine("  tokens <file.tr>  Display the scanned tokens stream");
                Console.WriteLine("  parse <file.tr>   Verify syntax and display AST summary\n");

                Console.Write("Enter .tr file path (or press ENTER to run 'main.tr'): ");
                string? input = Console.ReadLine()?.Trim('"', ' ', '\'');

                if (string.IsNullOrWhiteSpace(input))
                {
                    filePath = FindSampleFile("main.tr") ?? FindSampleFile("ejemplo.tr");
                }
                else
                {
                    filePath = input;
                }
            }
            else if (args.Length == 1)
            {
                if (args[0].Equals("--help", StringComparison.OrdinalIgnoreCase) || args[0].Equals("-h", StringComparison.OrdinalIgnoreCase))
                {
                    PrintBanner();
                    Console.WriteLine("Usage: tria [run|tokens|parse] <file.tr>");
                    return 0;
                }
                filePath = args[0];
            }
            else
            {
                command = args[0].ToLowerInvariant();
                filePath = args[1];
            }

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"error: file not found: '{filePath}'");
                Console.ResetColor();
                return 1;
            }

            string fileName = Path.GetFileName(filePath);
            string sourceCode = File.ReadAllText(filePath, Encoding.UTF8);

            // ==========================================
            // STAGE 1: LEXICAL ANALYSIS (LEXER)
            // ==========================================
            var lexer = new TriaLexer(sourceCode, fileName);
            var (tokens, lexicalErrors) = lexer.Tokenize();

            if (command == "tokens")
            {
                PrintBanner();
                PrintTokensTable(tokens);
                PrintDiagnostics(lexicalErrors, fileName);
                return lexicalErrors.Count > 0 ? 1 : 0;
            }

            if (lexicalErrors.Count > 0)
            {
                PrintDiagnostics(lexicalErrors, fileName);
                return 1;
            }

            // ==========================================
            // STAGE 2: SYNTACTIC ANALYSIS (PARSER)
            // ==========================================
            var parser = new TriaParser(tokens, fileName, sourceCode);
            var (programAst, syntaxErrors) = parser.Parse();

            if (command == "parse")
            {
                PrintBanner();
                if (syntaxErrors.Count == 0 && programAst != null)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"success: parsed {programAst.Statements.Count} top-level statements from '{fileName}' with 0 errors.");
                    Console.ResetColor();
                    return 0;
                }

                PrintDiagnostics(syntaxErrors, fileName);
                return 1;
            }

            if (syntaxErrors.Count > 0 || programAst == null)
            {
                PrintDiagnostics(syntaxErrors, fileName);
                return 1;
            }

            // ==========================================
            // STAGE 3: INTERPRETATION (TREE-WALKING)
            // ==========================================
            var interpreter = new TriaInterpreter(fileName, sourceCode);
            var (execSuccess, runtimeErrors) = interpreter.Interpret(programAst);

            if (!execSuccess || runtimeErrors.Count > 0)
            {
                PrintDiagnostics(runtimeErrors, fileName);
                return 1;
            }

            return 0;
        }

        private static string? FindSampleFile(string fileName)
        {
            if (File.Exists(fileName)) return fileName;
            string devPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", fileName);
            if (File.Exists(devPath)) return devPath;
            return null;
        }

        private static void PrintBanner()
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("======================================================================");
            Console.WriteLine("                  TRIA Programming Language (v0.3)                    ");
            Console.WriteLine("               Tree-Walking Interpreter & Compiler Frontend           ");
            Console.WriteLine("======================================================================\n");
            Console.ResetColor();
        }

        private static void PrintTokensTable(List<Token> tokens)
        {
            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("----------------------------------------------------------------------");
            Console.WriteLine($"{"LOC",-9} {"TOKEN TYPE",-16} {"LEXEME",-26} {"LITERAL"}");
            Console.WriteLine("----------------------------------------------------------------------");
            Console.ResetColor();

            foreach (var token in tokens)
            {
                if (token.Type == TokenType.EndOfFile)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine(token.ToString());
                    Console.ResetColor();
                    continue;
                }
                Console.WriteLine(token.ToString());
            }
            Console.WriteLine("----------------------------------------------------------------------\n");
        }

        private static void PrintDiagnostics(List<Diagnostic> diagnostics, string fileName)
        {
            if (diagnostics.Count == 0) return;

            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\nerror: processing '{fileName}' failed with {diagnostics.Count} error(s):\n");
            Console.ResetColor();

            foreach (var diag in diagnostics)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(diag.Format());
                Console.ResetColor();
                Console.WriteLine();
            }
        }
    }
}
