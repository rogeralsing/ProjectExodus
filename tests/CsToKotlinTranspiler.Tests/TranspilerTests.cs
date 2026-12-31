using System;
using Xunit;

namespace CsToKotlinTranspiler.Tests;

public class TranspilerTests
{
    [Fact]
    public void TranslatesConsoleWriteLine()
    {
        var code = "using System;\nclass Example { void Main() { Console.WriteLine(\"hello\"); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("println(\"hello\")", kt);
    }

    [Fact]
    public void TranslatesConsoleReadLine()
    {
        var code = "using System;\nclass Example { void Main() { var res = Console.ReadLine(); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("readln()", kt);
    }

    [Fact]
    public void TranslatesUnknownObjectCreation()
    {
        // Types that aren't resolved by Roslyn should still emit their name
        // so simple constructor calls are preserved in the output.
        var code = "using System; class Example { void Main() { Console.WriteLine(new Rule(\\\"foo\\\")); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("Rule(", kt);
        Assert.DoesNotContain("/* Rule */", kt);
    }

    [Fact]
    public void TranslatesConditionalOperator()
    {
        var code = "class Example { string Foo() { return 1 > 2 ? \"a\" : \"b\"; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("if (1 > 2) \"a\" else \"b\"", kt);
    }

    [Fact]
    public void TranslatesArrayAndLoop()
    {
        var code = "class Example { string Join(string[] strings) { var x=\"\"; foreach(var s in strings) { x += \",\" + s; } return x; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("for(s in strings)", kt);
    }

    [Fact]
    public void TranslatesLinq()
    {
        var code = "using System.Linq;\nclass Example { void Linq() { int[] ints = {1,2,3,4,5}; var big = ints.Where(i => i > 4).Select(i => i * 2).ToList(); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val big = ints.filter{it > 4}.map{it * 2}.toList()", kt);
    }

    [Fact]
    public void TranslatesLinqQuerySyntax()
    {
        var code = "using System.Linq;\nclass Example { void LinqQuery() { int[] ints = {1,2,3,4,5}; var big = (from i in ints where i > 4 select i * 2).ToList(); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val big = (ints.filter{it > 4}.map{it * 2}).toList()", kt);
    }

    [Fact]
    public void TranslatesDelegates()
    {
        var code = "using System;\nclass Example { void Delegates() { Action<int,string> del = (a,b)=>{ Console.WriteLine(\"{0} {1}\", a, b); }; del(1,\"x\"); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val del = {a, b ->", kt);
    }

    [Fact]
    public void TranslatesProperty()
    {
        var code = "class Example { public string Name { get; set; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("var name : String", kt);
    }

    [Fact]
    public void TranslatesReadonlyFieldToVal()
    {
        var code = "class Example { private readonly int x = 5; }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val x : Int = 5", kt);
    }

    [Fact]
    public void TranslatesForLoop()
    {
        var code = "class Example { void Loop(int n) { for(int i = 0; i < n; i++) { var x = i; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("for (i in 0 until n)", kt);
    }

    [Fact]
    public void KeepsForLoopIncrementorInWhile()
    {
        var code = "class Example { void Loop(int n) { var i = 0; for(; i < n; i++) { var x = i; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"while \(i < n\) \{\s*val x = i\s+i\+\+\s*\}", kt);
    }

    [Fact]
    public void KeepsAllForLoopIncrementorsWithoutBraces()
    {
        var code = "class Example { void Loop(int n, int j) { var i = 0; for(; i < n; i++, j += 2) Foo(i); } void Foo(int i) { } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"while \(i < n\) \{\s*foo\(i\)\s+i\+\+\s+j \+= 2\s*\}", kt);
    }

    [Fact]
    public void RunsForLoopIncrementorBeforeContinue()
    {
        var code = "class Example { void Loop(int n) { var i = 0; for(; i < n; i++) { if (i == 1) { continue; } if (i == 2) continue; var x = i; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"if \(i == 1\) \{\s*i\+\+\s+continue\s*\}\s*if \(i == 2\)\s*\{\s*i\+\+\s+continue\s*\}\s*val x = i\s+i\+\+\s*\}", kt);
    }

    [Fact]
    public void DoesNotRunOuterIncrementorBeforeInnerLoopContinue()
    {
        var code = "class Example { void Loop(int n) { var i = 0; for(; i < n; i++) { while (n > 5) { continue; } } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"while \(n > 5\) \{\s*continue\s*\}\s*i\+\+\s*\}", kt);
    }

    [Theory]
    [InlineData("<")]
    [InlineData("<=")]
    public void TranslatesForLoopWithoutDeclarationToWhile(string op)
    {
        // Without a loop variable there is no range to iterate, so only the condition is kept.
        var code = "class Example { void Loop(int n) { var i = 0; for(; i " + op + " n;) { i++; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"while \(i " + op + @" n\)\s*\{\s*i\+\+\s*\}", kt);
        Assert.DoesNotContain("for (", kt);
    }

    [Theory]
    [InlineData("i++")]
    [InlineData("i--")]
    [InlineData("++i")]
    [InlineData("--i")]
    public void TranslatesIncrementedLocalToVar(string expression)
    {
        var code = "class Example { void Foo() { var i = 0; var j = 0; " + expression + "; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("var i = 0", kt);
        Assert.Contains("val j = 0", kt);
    }

    [Fact]
    public void TranslatesIncrementedFieldToVar()
    {
        var code = "class Example { private int count = 0; void Foo() { count++; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("var count", kt);
    }

    [Fact]
    public void TranslatesWhileLoop()
    {
        var code = "class Example { void Loop() { var i = 0; while(i < 10) { i++; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("while (i < 10)", kt);
    }

    [Fact]
    public void TranslatesIfElse()
    {
        var code = "class Example { string Foo(int x) { if(x > 0) { return \"a\"; } else { return \"b\"; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("if (x > 0)", kt);
        Assert.Contains("else", kt);
    }

    [Fact]
    public void TranslatesClassAndMethod()
    {
        var code = "class Calculator { public int Add(int a, int b) { return a + b; } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("class Calculator", kt);
        Assert.Contains("fun add", kt);
    }

    [Fact]
    public void TranslatesRecord()
    {
        var code = "public record Person(string Name, int Age);"; // record -> data class
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("data class Person", kt);
        Assert.Contains("val name : String", kt);
        Assert.Contains("val age : Int", kt);
    }

    [Fact]
    public void TranslatesSwitchStatement()
    {
        var code = "class Example { string Foo(int x) { switch(x) { case 1: return \"a\"; default: return \"b\"; } } }"; // switch -> when
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("when (tmp)", kt);
        Assert.Contains("1 ->", kt);
        Assert.Contains("else ->", kt);
    }

    [Fact]
    public void TranslatesCaseSharedWithDefaultToElse()
    {
        var code = "class Example { string Foo(int x) { switch(x) { case 1: return \"a\"; case 2: default: return \"b\"; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("else -> {", kt);
    }

    [Fact]
    public void TranslatesSharedTypePatterns()
    {
        var code = "class Example { string Foo(object x) { switch(x) { case int _: case string _: return \"a\"; default: return \"b\"; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("is Int, is String -> {", kt);
    }

    [Fact]
    public void TranslatesConstantSharedWithTypePattern()
    {
        var code = "class Example { string Foo(object x) { switch(x) { case 1: case string _: return \"a\"; default: return \"b\"; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("1, is String -> {", kt);
    }

    [Fact]
    public void CommentsUnsupportedCasePattern()
    {
        var code = "class Example { string Foo(int x) { switch(x) { case > 5: return \"a\"; default: return \"b\"; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: case pattern > 5 */", kt);
    }

    [Fact]
    public void TranslatesTryCatch()
    {
        var code = "using System; class Example { void Foo() { try { Console.WriteLine(\"a\"); } catch(Exception ex) { Console.WriteLine(ex.Message); } } }"; // try/catch preserved
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("try", kt);
        Assert.Contains("catch (ex : Exception)", kt);
    }

    [Fact]
    public void TranslatesCatchWithoutDeclaration()
    {
        // A bare catch has no declaration in C#, but Kotlin requires a named, typed parameter.
        var code = "using System; class Example { void Foo() { try { Console.WriteLine(\"a\"); } catch { Console.WriteLine(\"failed\"); } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"try\s*\{\s*println\(""a""\)\s*\}\s*catch \(exception : Throwable\)\s*\{\s*println\(""failed""\)\s*\}", kt);
    }

    [Fact]
    public void TranslatesTypedCatchFollowedByCatchWithoutDeclaration()
    {
        var code = "using System; class Example { void Foo() { try { Console.WriteLine(\"a\"); } catch(Exception ex) { Console.WriteLine(\"typed\"); } catch { Console.WriteLine(\"bare\"); } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Matches(@"catch \(ex : Exception\)\s*\{\s*println\(""typed""\)\s*\}\s*catch \(exception : Throwable\)\s*\{\s*println\(""bare""\)\s*\}", kt);
    }

    [Fact]
    public void TranslatesDelegateDeclaration()
    {
        var code = "public delegate int Adder(int a, int b);";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("typealias Adder = (Int, Int) -> Int", kt);
    }

    [Fact]
    public void UsingStatementCommented()
    {
        var code = "using System; class Example { void Foo() { using(var d = new Dummy()) { } } class Dummy : IDisposable { public void Dispose() { } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: using statement", kt);
        Assert.Contains("using(var d = new Dummy())", kt);
    }

    [Fact]
    public void FixedStatementCommented()
    {
        var code = "unsafe class Example { void Foo(int[] arr) { fixed(int* p = arr) { } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: fixed statement", kt);
        Assert.Contains("fixed(int* p = arr)", kt);
    }

    [Fact]
    public void CheckedStatementCommented()
    {
        var code = "class Example { void Foo() { checked { int x = int.MaxValue + 1; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: checked statement", kt);
        Assert.Contains("checked {", kt);
    }

    [Fact]
    public void UnsafeStatementCommented()
    {
        var code = "class Example { void Foo() { unsafe { int x = 0; } } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: unsafe statement", kt);
        Assert.Contains("unsafe {", kt);
    }

    [Fact]
    public void PointerTypeCommented()
    {
        var code = "unsafe class Example { int* ptr; }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("/* unsupported: pointer type", kt);
        Assert.Contains("int* ptr", kt);

    }
    public void TranslatesRegex()
    {
        var code = "using System.Text.RegularExpressions; class Example { void Foo() { var ok = Regex.IsMatch(\"abc\", \"a.c\"); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("Regex(\"a.c\").containsMatchIn(\"abc\")", kt);
    }

    [Fact]
    public void TranslatesEncodingUtf8()
    {
        var code = "using System.Text; class Example { void Foo(byte[] b) { var s = Encoding.UTF8.GetString(b); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("String(b, Charsets.UTF_8)", kt);
    }

    [Fact]
    public void KeepsConvertToInt32WhenConvertIsUnresolved()
    {
        var code = "class Example { int Foo(object value) { return Convert.ToInt32(value); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("return Convert.", kt);
    }

    [Fact]
    public void KeepsConvertToInt32WhenConvertIsResolved()
    {
        var code = "using System; class Example { int Foo(object value) { return Convert.ToInt32(value); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("return Convert.toInt32(value)", kt);
    }

    [Fact]
    public void KeepsGetStringOnUnresolvedReceiverType()
    {
        var code = "using System.Text.Json; class Example { string Foo(ref Utf8JsonReader reader) { return reader.GetString(); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("return reader.", kt);
    }

    [Fact]
    public void TranslatesMethodOnUnresolvedReceiverWithMatchingName()
    {
        var code = "class Example { void Foo(IContext context, PID pid) { context.Tell(pid, 1); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("context.send(pid, 1)", kt);
    }

    [Fact]
    public void TranslatesLinqWithUnresolvedLambdaBody()
    {
        var code = "using System.Linq; class Example { void Foo(int[] xs) { var a = xs.Where(x => Missing.Check(x)); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("xs.filter{", kt);
    }

    [Fact]
    public void KeepsUserDefinedGetString()
    {
        var code = "class My { public string GetString(byte[] b) { return null; } } class Example { void Foo(My m, byte[] b) { var s = m.GetString(b); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val s = m.getString(b)", kt);
    }

    [Fact]
    public void TranslatesGetStringOnDerivedEncoding()
    {
        var code = "using System.Text; class Example { void Foo(byte[] b) { var s = new UTF8Encoding().GetString(b); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("UTF8Encoding().decodeToString(b)", kt);
    }

    [Fact]
    public void KeepsListContains()
    {
        var code = "using System.Collections.Generic; class Example { void Foo(List<int> l) { var c = l.Contains(1); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val c = l.contains(1)", kt);
    }

    [Fact]
    public void TranslatesListToArray()
    {
        var code = "using System.Collections.Generic; class Example { void Foo(List<int> l) { var a = l.ToArray(); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("val a = l.toTypedArray()", kt);
    }

    [Fact]
    public void TranslatesBitConverter()
    {
        var code = "using System; class Example { int Foo(byte[] b) { return BitConverter.ToInt32(b,0); } }";
        var kt = KotlinTranspiler.Transpile(code);
        Assert.Contains("ByteBuffer.wrap(b).order(ByteOrder.LITTLE_ENDIAN).getInt(0)", kt);

    }
}
