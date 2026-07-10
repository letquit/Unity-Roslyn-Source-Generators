using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using FxResources.System.Text;
using System.CodeDom.Compiler;
using System.IO;
using System.Text;

namespace ExampleGenerators;

/// <summary>
/// 增量源码生成器示例：在编译期向 Assembly-CSharp 注入自动生成的 C# 类。
/// 
/// 💡 核心理念映射：
/// "永远不要让人类去做机器的工作" → 凡是可以通过编译期静态分析推导出的代码，
/// 都不应由人类手写。本生成器将"编写模板化方法"这一机械劳动
/// 从开发者的日常工作中彻底移除，转由编译器在构建时自动完成。
/// 
/// 💡 IIncrementalGenerator vs ISourceGenerator（底部注释掉的旧API）：
/// 增量生成器采用声明式数据管道 + 缓存语义，仅在输入变更时重新执行；
/// 旧版 ISourceGenerator 每次编译都全量执行 Execute，无法利用缓存。
/// 在 Unity 频繁触发域重载/热重编的场景下，增量模型是性能刚需。
/// </summary>
[Generator]
public class ExampleSourceGenerator : IIncrementalGenerator
{
    /// <summary>
    /// 初始化增量生成管线：声明数据源与输出动作的绑定关系。
    /// 
    /// 💡 增量模型的核心契约：
    /// Initialize 仅定义"当 X 变化时，执行 Y"的声明式规则，
    /// 而非命令式的"现在执行 Y"。Roslyn 基础设施负责追踪 X 的变更，
    /// 仅在语义等价性被打破时才触发 Y 的重新执行。
    /// 这使得生成器在 IDE 实时编辑和 Unity 域重载中保持亚毫秒级响应。
    /// 
    /// 💡 CompilationProvider 的选择意图：
    /// 此处以整个 Compilation 作为输入源，适用于需要检查程序集级元数据的场景。
    /// 在实际项目中，通常会替换为更精细的语法/符号提供者
    /// （如 SyntaxValueProvider.ForAttributeWithMetadataName），
    /// 以缩小缓存失效粒度，避免无关文件修改触发生成器重跑。
    /// </summary>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var compilationProvider = context.CompilationProvider;
        
        // RegisterSourceOutput 是增量管线的终端节点：
        // 将上游数据源（compilationProvider）与输出生成动作绑定。
        // lambda 仅在 compilation 的语义内容发生变更时被调用，
        // 相同语义的 Compilation 实例会命中缓存，跳过生成逻辑。
        context.RegisterSourceOutput(compilationProvider, (ctx, compilation) =>
        {
            // 限定生成范围至 Assembly-CSharp：
            // Unity 项目的用户脚本默认编译到此程序集。
            // 避免向 UnityEngine、UnityEditor 等引擎程序集注入代码，
            // 防止污染引擎命名空间或触发安全限制。
            if (compilation.AssemblyName == "Assembly-CSharp")
            {
                ctx.AddSource("ExampleSourceGenerator.g.cs", GeneratedSource());
            }
        });
    }
    
    /// <summary>
    /// 生成源码文本：使用 IndentedTextWriter 构建格式正确的 C# 代码。
    /// 
    /// 💡 IndentedTextWriter 的价值：
    /// 手动拼接字符串极易产生缩进错乱、括号不匹配等格式问题，
    /// 生成的代码难以阅读和调试。IndentedTextWriter 通过 Indent++/-- 
    /// 自动管理嵌套层级，确保输出代码始终符合 C# 排版规范，
    /// 使生成结果可直接被人类审阅和 IDE 格式化。
    /// 
    /// 💡 SourceText.From 的编码选择：
    /// 显式指定 UTF-8 确保生成文件在所有平台和编辑器中一致解码，
    /// 避免因系统默认编码差异导致的中文注释/字符串字面量乱码。
    /// </summary>
    private SourceText GeneratedSource()
    {
        using var sourceStream = new StringWriter();
        using var codeWriter = new IndentedTextWriter(sourceStream);
        codeWriter.WriteLine("using System;");
         codeWriter.WriteLine("namespace ExampleSourceGenerated {");
         codeWriter.Indent++;
         
         codeWriter.WriteLine("public class ExampleSourceGenerated {");
         codeWriter.Indent++;
         
         codeWriter.WriteLine("public static string GetTestText()");
         codeWriter.WriteLine("{");
         codeWriter.Indent++;
         
         // 生成一个返回固定字符串的静态方法。
         // 此方法在运行时零开销——它不是反射、不是动态代理，
         // 而是与普通手写代码完全等价的 IL 指令，
         // 享受 JIT/AOT 的全部优化待遇。
         codeWriter.WriteLine("return \"This is from source generator - Generated at build time\";");
         
         codeWriter.Indent--;
         codeWriter.WriteLine("}");
         
         codeWriter.Indent--;
         codeWriter.WriteLine("}");
         
         codeWriter.Indent--;
         codeWriter.WriteLine("}");

         return SourceText.From(sourceStream.ToString(), Encoding.UTF8);
    }
}

// ─── 旧版 ISourceGenerator API（已弃用，仅作对照参考）─────────────────────
// 
// 💡 为什么保留这段注释代码？
// 它展示了增量生成器出现之前的同步生成模型：
//   - Execute 在每次编译时无条件全量执行，无缓存语义
//   - MemoryStream + StreamWriter 需手动 Flush，易遗漏导致空输出
//   - canBeEmbedded: true 是旧 API 特有的嵌入控制参数，增量模型已内建处理
// 
// 在 Unity 编辑器中，每次脚本修改都会触发域重载和重新编译，
// 旧版生成器的全量执行会导致编辑器卡顿随项目规模线性增长。
// IIncrementalGenerator 通过声明式管道 + 值相等性比较，
// 将不必要的重执行降至接近零，这是"让机器高效工作"的前提。
//
// [Generator]
// public class ExampleSourceGenerator : ISourceGenerator
// {
//     public void Initialize(GeneratorInitializationContext context)
//     {
//         // noop
//     }
//
//     public void Execute(GeneratorExecutionContext context)
//     {
//         MemoryStream sourceStream = new();
//         StreamWriter sourceStreamWriter = new(sourceStream, Encoding.UTF8);
//         IndentedTextWriter codeWriter = new(sourceStreamWriter);
//         
//         codeWriter.WriteLine("using System;");
//         codeWriter.WriteLine("namespace ExampleSourceGenerated {");
//         codeWriter.Indent++;
//         
//         codeWriter.WriteLine("public class ExampleSourceGenerated {");
//         codeWriter.Indent++;
//         
//         codeWriter.WriteLine("public static string GetTestText()");
//         codeWriter.WriteLine("{");
//         codeWriter.Indent++;
//         
//         codeWriter.WriteLine("return \"This is from source generator - Generated at build time\";");
//         
//         codeWriter.Indent--;
//         codeWriter.WriteLine("}");
//         
//         codeWriter.Indent--;
//         codeWriter.WriteLine("}");
//         
//         codeWriter.Indent--;
//         codeWriter.WriteLine("}");
//         
//         sourceStreamWriter.Flush();
//         
//         context.AddSource("ExampleSourceGenerator.g.cs", SourceText.From(sourceStream, Encoding.UTF8, canBeEmbedded: true));
//     }
// }