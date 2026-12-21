using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace CasaEngine.Tests;

/// <summary>
/// Every zero-allocation window of this project opens with <see cref="AllocationWindow.Start"/> (see its comment for why a
/// direct read of <see cref="GC.GetAllocatedBytesForCurrentThread"/> is not exact). This test reads the sources of the
/// project and fails on a window opened by a direct read.<para/>
/// A local initialised by a direct read opens a window when its block later subtracts it (<c>... - before</c>) or compares it
/// to a later read (<c>Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread())</c>). A read that ends a window (it is
/// only ever on the left of a subtraction) is not a start, and neither is a read in a loop of a member that has already
/// opened its window with <see cref="AllocationWindow.Start"/> or a local <c>StartWindow()</c> before that loop.
/// </summary>
public class AllocationWindowGuardTests
{
    private const string CounterRead = nameof(GC) + "." + nameof(GC.GetAllocatedBytesForCurrentThread);

    // The only exceptions, by file (relative to CasaEngine.Tests, '/' separators) and member, with their reason.
    private static readonly (string File, string Member, string Reason)[] Exceptions =
    [
        ("UI/Backend/DesktopFrameGpuAllocationTests.cs", "MeasureFrames",
            "reads a and b at each iteration, inside the window that StartWindow() opened before the loop"),
        ("UI/Backend/DesktopFrameGpuAllocationTests.cs", "StartWindow",
            "reads the counter right after its blocking GC, like AllocationWindow.Start"),
        ("UI/Backend/DrawTransactionRearmGpuTests.cs", "StartWindow",
            "reads the counter right after its blocking GC, like AllocationWindow.Start"),
        ("AllocationWindow.cs", "Start", "reads the counter right after its blocking GC"),
    ];

    [Fact]
    public void NoZeroAllocationWindow_OpensWithADirectCounterRead()
    {
        string testsRoot = Path.Combine(FindRepositoryRoot(), "CasaEngine.Tests");
        var found = new List<string>();
        foreach (string path in Directory.EnumerateFiles(testsRoot, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(testsRoot, path).Replace('\\', '/');
            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(path);
            if (!text.Contains(nameof(GC.GetAllocatedBytesForCurrentThread), StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var start in FindDirectWindowStarts(text))
            {
                if (!Exceptions.Any(e => e.File == relative && e.Member == start.Member))
                {
                    found.Add($"{relative}:{start.Line}: {start.Text} (open the window with AllocationWindow.Start())");
                }
            }
        }

        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found));
    }

    [Fact]
    public void TheRule_FindsTheStartsOnly()
    {
        const string source = """
            class Sample
            {
                void Direct()
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    Run();
                    Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
                }

                void Compared()
                {
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    Run();
                    Assert.Equal(start, GC.GetAllocatedBytesForCurrentThread());
                }

                void Opened()
                {
                    var before = AllocationWindow.Start();
                    Run();
                    var after = GC.GetAllocatedBytesForCurrentThread();
                    Assert.Equal(0L, after - before);
                }

                long PerIteration()
                {
                    long total = 0;
                    StartWindow();
                    for (int i = 0; i < 10; i++)
                    {
                        long a = GC.GetAllocatedBytesForCurrentThread();
                        Run();
                        total += GC.GetAllocatedBytesForCurrentThread() - a;
                    }

                    return total;
                }

                long LoopWithoutAnOpenWindow()
                {
                    long total = 0;
                    for (int i = 0; i < 10; i++)
                    {
                        long before = GC.GetAllocatedBytesForCurrentThread();
                        Run();
                        total += GC.GetAllocatedBytesForCurrentThread() - before;
                    }

                    return total;
                }

                long Unused()
                {
                    var read = GC.GetAllocatedBytesForCurrentThread();
                    return read;
                }
            }
            """;

        var starts = FindDirectWindowStarts(source);

        Assert.Equal(new[] { "Direct", "Compared", "LoopWithoutAnOpenWindow" }, starts.Select(s => s.Member));
        Assert.Equal(new[] { 5, 12, 44 }, starts.Select(s => s.Line));
    }

    private static List<(string Member, int Line, string Text)> FindDirectWindowStarts(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();
        var starts = new List<(string Member, int Line, string Text)>();
        foreach (var declarator in root.DescendantNodes().OfType<VariableDeclaratorSyntax>())
        {
            if (declarator.Initializer?.Value is not InvocationExpressionSyntax read || !IsCounterRead(read)
                || declarator.Parent?.Parent is not LocalDeclarationStatementSyntax declaration
                || declaration.Parent is not BlockSyntax scope)
            {
                continue;
            }

            string name = declarator.Identifier.ValueText;
            if (!OpensAWindow(scope, declaration, name) || IsInsideAnOpenWindow(declaration))
            {
                continue;
            }

            int line = declaration.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
            starts.Add((MemberName(declaration), line, declaration.ToString().Trim()));
        }

        return starts;
    }

    private static bool IsCounterRead(InvocationExpressionSyntax invocation)
    {
        string expression = invocation.Expression.ToString().Replace(" ", string.Empty);
        return invocation.ArgumentList.Arguments.Count == 0
               && (expression == CounterRead || expression == "System." + CounterRead);
    }

    // After the declaration, the block subtracts the local, or compares it to a later read with Assert.Equal.
    private static bool OpensAWindow(BlockSyntax scope, LocalDeclarationStatementSyntax declaration, string name)
    {
        foreach (var node in scope.DescendantNodes().Where(n => n.SpanStart > declaration.Span.End))
        {
            if (node is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.SubtractExpression } subtraction
                && subtraction.Right is IdentifierNameSyntax right && right.Identifier.ValueText == name)
            {
                return true;
            }

            if (node is InvocationExpressionSyntax { ArgumentList.Arguments.Count: 2 } assert
                && assert.Expression.ToString().EndsWith("Assert.Equal", StringComparison.Ordinal)
                && assert.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax expected
                && expected.Identifier.ValueText == name
                && assert.ArgumentList.Arguments[1].Expression is InvocationExpressionSyntax actual
                && IsCounterRead(actual))
            {
                return true;
            }
        }

        return false;
    }

    // The read is in a loop of a member that called AllocationWindow.Start() or StartWindow() before that loop.
    private static bool IsInsideAnOpenWindow(LocalDeclarationStatementSyntax declaration)
    {
        var loop = declaration.Ancestors().FirstOrDefault(a =>
            a is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax);
        var member = Member(declaration);
        if (loop == null || member == null || !member.Span.Contains(loop.Span))
        {
            return false;
        }

        return member.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(invocation =>
            invocation.SpanStart < loop.SpanStart
            && invocation.ArgumentList.Arguments.Count == 0
            && invocation.Expression.ToString().Replace(" ", string.Empty) is "AllocationWindow.Start" or "StartWindow");
    }

    private static SyntaxNode Member(SyntaxNode node)
    {
        return node.Ancestors().FirstOrDefault(a =>
            a is LocalFunctionStatementSyntax or BaseMethodDeclarationSyntax or AccessorDeclarationSyntax);
    }

    private static string MemberName(SyntaxNode node)
    {
        return Member(node) switch
        {
            LocalFunctionStatementSyntax local => local.Identifier.ValueText,
            MethodDeclarationSyntax method => method.Identifier.ValueText,
            ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
            AccessorDeclarationSyntax accessor => accessor.Keyword.ValueText,
            _ => "?",
        };
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root from the test output directory.");
    }
}
