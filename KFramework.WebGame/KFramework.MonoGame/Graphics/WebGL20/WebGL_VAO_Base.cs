namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL VAO 接口：只规定「创建布局 + 绑定/解绑 + 释放」的契约。
    /// 具体的 VAO / VBO / IBO 句柄与顶点属性配置全部由各自子类持有和实现。
    /// </summary>
    internal interface WebGL_VAO_Base : IDisposable
    {
        /// <summary>创建 VAO / 缓冲并配置顶点属性。</summary>
        void CreateVAOLayout();

        /// <summary>绑定本 VAO。</summary>
        void Bind();

        /// <summary>解绑 VAO（绑回默认 VAO 0）。</summary>
        void Unbind();
    }
}
