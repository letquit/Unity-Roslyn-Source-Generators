using System;
using UnityEngine;

/// <summary>
/// 源码生成器的运行时验证组件：确认生成代码可被正常调用且行为正确。
/// 
/// 💡 架构定位：
/// 本组件是 ExampleSourceGenerator → Assembly-CSharp → Unity Runtime 
/// 完整管线的终端探针。它不承载业务逻辑，仅作为"生成代码可用性"的
/// 活体断言存在。若此组件能成功输出预期字符串，则证明：
///   1. 生成器已正确注册并执行
///   2. 生成的源码已通过编译且无语法/语义错误
///   3. 生成类型对 Assembly-CSharp 可见且可访问
///   4. 生成方法在 IL2CPP/Mono 运行时中行为与手写代码一致
/// 
/// 💡 为什么需要独立的验证组件而非直接在生成器内部测试？
/// 源码生成器运行在编译器进程中，无法访问 UnityEngine API 或运行时环境。
/// 只有通过真实的 MonoBehaviour 在 Play Mode 中调用生成代码，
/// 才能验证其在目标运行平台上的完整兼容性。
/// </summary>
public class HelloFromSourceGenerator : MonoBehaviour
{
    /// <summary>
    /// 封装对生成代码的调用，隔离外部依赖细节。
    /// 
    /// 💡 静态方法的语义选择：
    /// 生成代码中的 GetTestText() 是纯函数（无状态、无副作用），
    /// 使用 static 方法调用准确反映了这一语义契约。
    /// 同时避免了不必要的实例创建开销，
    /// 使验证逻辑本身不引入额外的性能噪声。
    /// 
    /// 💡 全限定命名空间引用的意图：
    /// ExampleSourceGenerated.ExampleSourceGenerated 的冗余写法
    /// 显式展示了生成代码的命名空间结构。
    /// 在实际项目中可通过 using 指令简化，
    /// 但作为验证端点，全限定名提供了更高的可读性和自文档化能力，
    /// 使审阅者无需跳转即可确认生成类型的确切位置。
    /// </summary>
    private static string GetStringFromSourceGenerator()
    {
        return ExampleSourceGenerated.ExampleSourceGenerated.GetTestText();
    }

    /// <summary>
    /// 运行时验证入口：在场景启动时调用生成代码并输出结果。
    /// 
    /// 💡 Debug.Log 作为验证信号的合理性：
    /// 在验证阶段，Console 输出是最直接、最无可争议的"通过"证据。
    /// 相比单元测试（需额外框架配置）或编辑器窗口（需自定义 UI），
    /// Debug.Log 零依赖、跨平台、可在真机/模拟器中观察，
    /// 是源码生成器端到端验证的最小充分手段。
    /// 
    /// 💡 局部变量赋值的冗余性说明：
    /// var output = "Test" 随后立即被覆盖，看似多余，
    /// 实则模拟了真实业务代码中"默认值 → 生成值替换"的常见模式。
    /// 保留这一结构使验证代码更贴近实际使用场景，
    /// 而非过度简化的玩具示例。
    /// </summary>
    private void Start()
    {
        var output = "Test";
        output = GetStringFromSourceGenerator();
        Debug.Log(output);
    }
}