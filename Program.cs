
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

class CSharpToC
{
    static int braceDepth = 0;

    static Stack<int> wrapperDepths = new Stack<int>();
    static Stack<string> classNames = new Stack<string>();
    static Stack<int> classDepths = new Stack<int>();

    static void Main(string[] args)
    {
        Console.BackgroundColor=ConsoleColor.White;
        Console.ForegroundColor=ConsoleColor.Black;
        Console.Clear();
        Console.WriteLine("C# TO C99 CONSOLE CONVERTER");
        Console.WriteLine("--------------------------");

        if (args.Length != 2)
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("CSharpToC.exe input.cs output.c");
            return;
        }

        string inputFile = args[0];
        string outputFile = args[1];

        try
        {
            if (!File.Exists(inputFile))
            {
                Console.WriteLine("Input file not found: " + inputFile);
                return;
            }

            string source = File.ReadAllText(inputFile, Encoding.UTF8);

            string result = ConvertToC(source);

            File.WriteAllText(
                outputFile,
                result,
                new UTF8Encoding(false)
            );

            Console.WriteLine();
            Console.WriteLine("Compilation successful!");
            Console.WriteLine("Input : " + inputFile);
            Console.WriteLine("Output: " + outputFile);
            Console.WriteLine("Target: C99");
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex.Message);
        }
    }

    // Main C# to C conversion routine
    static string ConvertToC(string source)
    {
        braceDepth = 0;
        wrapperDepths.Clear();
        classNames.Clear();
        classDepths.Clear();

        string[] lines = source.Replace("\r\n", "\n").Split('\n');

        List<string> output = new List<string>();

        output.Add("/* ------------------------------------------");
        output.Add("   Automatically generated C code");
        output.Add("   Translated from C#");
        output.Add("   Target: ANSI C / C99");
        output.Add("------------------------------------------ */");
        output.Add("#include <stdio.h>");
        output.Add("#include <stdlib.h>");
        output.Add("#include <stdbool.h>");
        output.Add("#include <string.h>");
        output.Add("");

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string t = line.Trim();

            if (t.Length == 0)
            {
                output.Add("");
                continue;
            }

            // Ignore using declarations
            if (t.StartsWith("using "))
                continue;

            // Remove namespace wrapper
            if (Regex.IsMatch(t, @"^namespace\s+"))
            {
                braceDepth++;
                wrapperDepths.Push(braceDepth);
                continue;
            }

            // Remove Program class wrapper
            if (Regex.IsMatch(t,
                @"^(public\s+|private\s+|internal\s+)?class\s+Program\b"))
            {
                braceDepth++;
                wrapperDepths.Push(braceDepth);
                continue;
            }

            // Detect normal class declarations
            Match classMatch = Regex.Match(
                t,
                @"^(public\s+|private\s+|internal\s+)?class\s+([A-Za-z_][A-Za-z0-9_]*)"
            );

            if (classMatch.Success)
            {
                string name = classMatch.Groups[2].Value;

                output.Add("typedef struct {");

                braceDepth++;

                classNames.Push(name);
                classDepths.Push(braceDepth);

                continue;
            }

            // Handle closing braces
            if (t == "}")
            {
                if (wrapperDepths.Count > 0 &&
                    wrapperDepths.Peek() == braceDepth)
                {
                    wrapperDepths.Pop();
                    braceDepth--;
                    continue;
                }

                if (classDepths.Count > 0 &&
                    classDepths.Peek() == braceDepth)
                {
                    string name = classNames.Pop();
                    classDepths.Pop();

                    output.Add("} " + name + ";");

                    braceDepth--;
                    continue;
                }

                output.Add("}");

                braceDepth--;
                continue;
            }

            // Handle opening braces
            if (t == "{")
            {
                output.Add("{");
                braceDepth++;
                continue;
            }

            // Main method
            Match mainMatch = Regex.Match(
                t,
                @"^static\s+void\s+Main\s*\(.*\)"
            );

            if (mainMatch.Success)
            {
                output.Add("int main(int argc, char *argv[])");
                continue;
            }

            // Console.WriteLine
            Match printMatch = Regex.Match(
                t,
                @"Console\.WriteLine\s*\((.*)\)\s*;"
            );

            if (printMatch.Success)
            {
                output.Add(
                    ConvertWriteLine(
                        line,
                        printMatch.Groups[1].Value
                    )
                );

                continue;
            }

            // Convert primitive types and modifiers
            string processed = line;

            processed = Regex.Replace(
                processed, @"\bstring\b", "char*"
            );

            processed = Regex.Replace(
                processed, @"\bboolean\b", "bool"
            );

            processed = Regex.Replace(
                processed, @"\bbool\b", "bool"
            );

            processed = Regex.Replace(
                processed, @"\bstatic\s+", ""
            );

            processed = Regex.Replace(
                processed, @"\bpublic\s+", ""
            );

            processed = Regex.Replace(
                processed, @"\bprivate\s+", ""
            );

            processed = Regex.Replace(
                processed, @"\binternal\s+", ""
            );

            // Preserve ordinary C-compatible statements
            output.Add(processed);

            // Update brace depth for inline blocks
            braceDepth += CountChar(t, '{');
            braceDepth -= CountChar(t, '}');
        }

        return string.Join("\n", output.ToArray()) + "\n";
    }

    // Convert Console.WriteLine into printf
    static string ConvertWriteLine(string original, string expression)
    {
        expression = expression.Trim();

        if (expression.Length == 0)
            return "printf(\"\\n\");";

        List<string> parts = SplitExpression(expression);

        StringBuilder format = new StringBuilder();
        List<string> variables = new List<string>();

        foreach (string partValue in parts)
        {
            string part = partValue.Trim();

            if (part.Length == 0)
                continue;

            // String literal
            if (part.StartsWith("\"") && part.EndsWith("\""))
            {
                string value = part.Substring(1, part.Length - 2);

                format.Append(value.Replace("%", "%%"));
            }
            else
            {
                // Assume integer expression
                format.Append("%d");
                variables.Add(part);
            }
        }

        format.Append("\\n");

        string result = "printf(\"" + format.ToString() + "\"";

        foreach (string variable in variables)
        {
            result += ", " + variable;
        }

        result += ");";

        return result;
    }

    // Split concatenation operators outside string literals
    static List<string> SplitExpression(string expression)
    {
        List<string> parts = new List<string>();

        StringBuilder current = new StringBuilder();

        bool insideString = false;
        bool escaped = false;

        for (int i = 0; i < expression.Length; i++)
        {
            char c = expression[i];

            if (c == '"' && !escaped)
                insideString = !insideString;

            if (c == '+' && !insideString)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }

            if (c == '\\' && !escaped)
                escaped = true;
            else
                escaped = false;
        }

        if (current.Length > 0)
            parts.Add(current.ToString());

        return parts;
    }

    // Count occurrences of a character
    static int CountChar(string text, char character)
    {
        int count = 0;

        foreach (char c in text)
        {
            if (c == character)
                count++;
        }

        return count;
    }
}
