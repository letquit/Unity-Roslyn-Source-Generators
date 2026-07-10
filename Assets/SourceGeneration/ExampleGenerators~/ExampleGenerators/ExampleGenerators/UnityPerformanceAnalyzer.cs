using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Linq;

namespace ExampleGenerators;

/// <summary>
/// Unity 性能分析器：在编译期自动检出 MonoBehaviour 中的常见性能反模式。
/// 
/// 💡 核心理念映射：
/// "永远不要让人类去做机器的工作" → 空 Update() 和过量 Debug.Log 是
/// 完全可通过语法树静态判定的确定性规则，不应消耗人类注意力。
/// 本分析器将这些检查从人脑卸载到编译器管线，
/// 使开发者专注于架构设计与业务逻辑，而非机械的性能守则记忆。
/// 
/// 💡 IIncrementalGenerator 作为分析载体的优势：
/// 传统 DiagnosticAnalyzer 虽也能完成此任务，但增量生成器提供了
/// 统一的数据管道抽象，使"分析"与"代码生成"可共享同一套缓存基础设施。
/// 当项目同时需要生成器和分析器时，这种统一性显著降低维护复杂度。
/// </summary>
[Generator]
public class UnityPerformanceAnalyzer : IIncrementalGenerator
{
    /// <summary>
    /// 初始化增量分析管线：定义从语法筛选到诊断报告的声明式数据流。
    /// 
    /// 💡 CreateSyntaxProvider 的两阶段设计意图：
    ///   predicate: 轻量级语法过滤，仅检查节点类型和基类名称，
    ///              不调用语义模型，可在毫秒内遍历数万节点。
    ///   transform: 仅对通过 predicate 的节点执行精确转换，
    ///              此处直接向下转型为 ClassDeclarationSyntax。
    /// 两阶段分离确保了缓存粒度最优——无关文件的语法变更
    /// 不会使已通过 predicate 的节点重新执行 transform。
    /// 
    /// 💡 Where(static node => node != null) 的必要性：
    /// transform 可能因并发或缓存不一致返回 null，
    /// 显式过滤避免下游 RegisterSourceOutput 接收到无效输入。
    /// static lambda 避免闭包分配，符合生成器零 GC 原则。
    /// </summary>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var syntaxProvider = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsPotentialMonoBehaviour(node),
                transform: static (context, _) => (ClassDeclarationSyntax)context.Node
            )
            .Where(static node => node != null);
        
        // RegisterSourceOutput 绑定分析结果与诊断报告动作。
        // 每个通过筛选的 ClassDeclarationSyntax 独立参与缓存比较，
        // 仅当该类的语法内容发生语义等价性破坏时才重新执行 lambda。
        context.RegisterSourceOutput(syntaxProvider, (ctx, classNode) =>
        {
            if (HasEmptyUpdateMethod(classNode))
            {
                var diagnostic = Diagnostic.Create(
                    EmptyUpdateRule,
                    classNode.Identifier.GetLocation(),
                    classNode.Identifier.Text
                );
                ctx.ReportDiagnostic(diagnostic);
            }

            if (HasExcessiveDebugLogs(classNode))
            {
                var diagnostic = Diagnostic.Create(
                    ExcessiveLogsRule,
                    classNode.Identifier.GetLocation(),
                    classNode.Identifier.Text
                );
                ctx.ReportDiagnostic(diagnostic);
            }
        });
    }

    /// <summary>
    /// UPA001: 空 Update() 方法检测规则。
    /// 
    /// 💡 为什么这是性能问题？
    /// Unity 对含有 Update() 的 MonoBehaviour 每帧无条件调用，
    /// 即使方法体为空，仍产生虚函数调用 + 原生/托管边界穿越开销。
    /// 数千个含空 Update 的对象累积可导致可观的 CPU 浪费。
    /// 删除空 Update 是最简单的零风险性能优化。
    /// </summary>
    private static readonly DiagnosticDescriptor EmptyUpdateRule = new(
        id: "UPA001",
        title: "Empty Update() Detected",
        messageFormat: "Class '{0}' contains an empty Update() method, which may harm performance",
        category: "Performance",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// UPA002: 过量 Debug.Log() 调用检测规则。
    /// 
    /// 💡 为什么这是性能问题？
    /// Debug.Log 即使在 Release 构建中未被剥离，仍会产生：
    ///   - 字符串格式化与分配
    ///   - 序列化调用栈用于编辑器定位
    ///   - 写入持久化日志文件的 I/O 开销
    /// ≥3 次调用通常意味着循环内日志或未清理的调试代码，
    /// 是热路径性能退化的常见诱因。
    /// </summary>
    private static readonly DiagnosticDescriptor ExcessiveLogsRule = new(
        id: "UPA002",
        title: "Excessive Debug.Log() Calls",
        messageFormat: "Class '{0}' contains excessive Debug.Log() calls, which may harm performance",
        category: "Performance",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    /// <summary>
    /// 检测类中是否存在 ≥3 次 Debug.Log 调用。
    /// 
    /// 💡 纯语法分析的边界意识：
    /// 此方法仅检查 InvocationExpression 的文本包含 "Debug.Log"，
    /// 不进行符号解析（不验证是否为 UnityEngine.Debug）。
    /// 这是有意为之的设计取舍：
    ///   - 避免引入语义模型依赖，保持 predicate/transform 阶段的缓存效率
    ///   - 误报率极低（用户自定义 Debug.Log 同名方法本身就是命名反模式）
    ///   - 若需精确判定，应在 transform 阶段传入 SemanticModel 并缓存符号信息
    /// </summary>
    private static bool HasExcessiveDebugLogs(ClassDeclarationSyntax classDecl) =>
        classDecl.Members.OfType<MethodDeclarationSyntax>()
            .SelectMany(m => m.Body?.Statements.OfType<ExpressionStatementSyntax>() ?? [])
            .Count(expr => expr.Expression is InvocationExpressionSyntax invocation &&
                           invocation.Expression.ToString().Contains("Debug.Log")) >= 3;
    
    /// <summary>
    /// 检测类是否包含方法体为空的 Update() 方法。
    /// 
    /// 💡 仅检查 Body?.Statements.Count == 0 的充分性：
    /// 不检查箭头表达式体（=>）、不检查仅含注释的方法体，
    /// 因为 C# 语法树中注释不属于 Statements 集合，
    /// 仅含注释的 Update() 其 Statements.Count 同样为 0。
    /// 箭头表达式体的 Update() 在 Unity 中极为罕见，
    /// 当前覆盖范围已满足实际工程需求。
    /// </summary>
    private static bool HasEmptyUpdateMethod(ClassDeclarationSyntax classDecl) => 
        classDecl.Members.OfType<MethodDeclarationSyntax>()
            .Any(m => m.Identifier.Text == "Update" && m.Body?.Statements.Count == 0);
    
    /// <summary>
    /// 轻量级语法谓词：快速判断节点是否为继承 MonoBehaviour 的类声明。
    /// 
    /// 💡 字符串比较 vs 语义模型：
    /// 此处使用 t.Type.ToString() == "MonoBehaviour" 而非符号解析，
    /// 是因为 predicate 阶段被设计为尽可能廉价。
    /// 语义模型查询涉及跨文件符号绑定，开销比字符串比较高数个数量级。
    /// 对于 Unity 项目而言，MonoBehaviour 的命名高度标准化，
    /// 字符串匹配的误判率在可接受范围内，
    /// 而获得的缓存命中率提升对编辑器响应速度有直接影响。
    /// </summary>
    private static bool IsPotentialMonoBehaviour(SyntaxNode node) =>
        node is ClassDeclarationSyntax classDecl &&
        classDecl.BaseList?.Types.Any(t => t.Type.ToString() == "MonoBehaviour") == true;
}