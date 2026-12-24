using System;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 统一引擎会话接口：WASM 引擎（<see cref="CppPikafishEngine"/>）与 C# NNUE 引擎
    /// （<see cref="CSharpEngineSession"/>，底层调用 KFramework.Pikafish.Engine）
    /// 都通过它向对局层暴露相同的生命周期与搜索能力。
    /// </summary>
    public interface IEngineSession
    {
        /// <summary>引擎类型。</summary>
        EngineKind Kind { get; }
        /// <summary>界面展示用的引擎/构建名称（如“线程 + SIMD”“C# NNUE 引擎”）。</summary>
        string DisplayLabel { get; }
        /// <summary>引擎是否已完成初始化并可接受搜索请求。</summary>
        bool IsInitialized { get; }
        /// <summary>初始化完成后回报的线程数、置换表与网络信息；未就绪时为 null。</summary>
        ReadyInfo? InfoReady { get; }
        /// <summary>由主循环每帧调用，推进引擎内部状态（拉取消息、处理加载进度等）。</summary>
        void Pump();
        /// <summary>发起一次搜索：返回实时 info 更新流与最终结果任务。</summary>
        Task<SearchHandle> AnalyzeAsync(GoParams parameters);
        /// <summary>请求中止当前搜索。</summary>
        void Stop();
        /// <summary>释放引擎资源。</summary>
        void Dispose();
        /// <summary>引擎发生错误（初始化失败、搜索异常等）时触发。</summary>
        event Action<PikafishError>? Error;
    }
}
