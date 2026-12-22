KFramework.Pikafish
===================

【本工程目标】（重点）
-------------------
实现一个完整的中国象棋游戏，并实现一个 NNUE 高效可更新神经网络，
覆盖从预训练到推理的全过程：

- 象棋游戏：棋盘、规则、着法生成、人机对弈与局面分析；
- NNUE 高效可更新神经网络：增量（delta）更新、特征变换与评估；
- 预训练：训练数据生成、网络训练与权重导出；
- 推理：浏览器端（WebAssembly）加载权重并实时评估。

【参考工程】
-----------
本工程参考以下两个工程：

1. D:\OpenSource\pikafish-js
   浏览器中运行 Pikafish 中国象棋引擎的前端 monorepo（FEN/着法/裁决规则、引擎 Worker、UCI 协议、NNUE 加载、棋盘演示）。

2. D:\OpenSource\Pikafish
   Pikafish 上游 C++ UCI 中国象棋引擎源码。

【移植方案】
-----------
把 D:\OpenSource\pikafish-js 的上层逻辑移植到 C#，底层渲染使用 KFramework.MonoGameExtend：
- 已移植（Game/ 目录，统一 namespace KFramework.Pikafish.WebClient）：
  rules（FEN / 着法生成 / 裁决 / 中文记谱）、UCI 编解码、引擎会话状态机、
  对局编排（难度 / 选子 / 悔棋 / 引擎走子 / 实时分析 / 提示）；
- 引擎底层复用 pikafish-js 的 Emscripten WASM + Worker，
  经 wwwroot/custom_js/pikafish-bridge.js 一推一拉通信；
- 渲染底层为 KFramework.MonoGameExtend，MainScene 绘制棋盘、棋子、高亮与面板。

目录结构：
  KFramework.Pikafish.slnx                        解决方案
  KFramework.Pikafish.Engine/                     象棋引擎库（预留）
  KFramework.Pikafish.WebClient/                  .NET 11 WebAssembly 游戏客户端
                                                  （基于 KFramework.MonoGame 的游戏模板，参考 KFramework.Game.Template）
    Program.cs / PikafishGame.cs                  入口与宿主
    Game/                                         移植的上层逻辑与场景
    wwwroot/custom_js/                            工程自有 JS 脚本（不含 jsengine/）：
                                                  pikafish-bridge.js（Worker 通信桥）、
                                                  engine.worker.js（Worker 运行时）、
                                                  pikafish.js（Emscripten glue）、
                                                  coi-serviceworker.js（COOP/COEP 垫片）
    wwwroot/engine/                               WASM 与 NNUE 权重：
                                                  pikafish.wasm / pikafish.nnue 取自
                                                  Maicarons/pikafish-js v1.0.0 的
                                                  lite-threads-simd 与 networks 发布资产（L1=512，严格配套）。
