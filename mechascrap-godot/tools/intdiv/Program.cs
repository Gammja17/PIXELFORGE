// 정수 나눗셈 찾기: JS 의 i / n 은 실수인데 C# 의 int / int 는 버림이라 조용히 달라진다. 일부러 버린 곳은 (int)( ... ) 나 '// 정수' 주석으로 표시
using System; using System.IO; using System.Linq;
using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp; using Microsoft.CodeAnalysis.CSharp.Syntax;
var root = args[0];
var files = Directory.GetFiles(root + "/src", "*.cs", SearchOption.AllDirectories);
var opt = new CSharpParseOptions(LanguageVersion.Preview);
var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), opt, f)).ToArray();
var refs = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(':').Concat(Directory.GetFiles(root + "/.godot/mono/temp/bin/Debug", "GodotSharp*.dll")).Select(p => MetadataReference.CreateFromFile(p));
var comp = CSharpCompilation.Create("x", trees, refs, new(OutputKind.DynamicallyLinkedLibrary));
int n = 0;
foreach (var t in trees)
{
    var m = comp.GetSemanticModel(t);
    foreach (var b in t.GetRoot().DescendantNodes().OfType<ExpressionSyntax>())
    {
        ExpressionSyntax l, r;
        if (b is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.DivideExpression } q) (l, r) = (q.Left, q.Right);
        else if (b is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.DivideAssignmentExpression } a) (l, r) = (a.Left, a.Right);
        else continue;
        bool I(ExpressionSyntax e) => m.GetTypeInfo(e).Type?.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_UInt32;
        if (!I(l) || !I(r)) continue;
        var p = t.GetLineSpan(b.Span).StartLinePosition; var line = t.GetText().Lines[p.Line].ToString();
        if (line.Contains("// 정수")) continue;
        Console.WriteLine($"{Path.GetRelativePath(root, t.FilePath)}:{p.Line + 1}: {b}"); n++;
    }
}
Console.WriteLine($"정수 나눗셈 {n}곳, 컴파일 오류 {comp.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error)}");
