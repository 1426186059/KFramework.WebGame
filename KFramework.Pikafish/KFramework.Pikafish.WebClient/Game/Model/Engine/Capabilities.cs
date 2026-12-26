using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 引擎构建/线程/Hash/变体选择（移植自 pikafish-js/packages/engine/src/capabilities.ts 与 variant.ts 的纯算法部分）。
    /// 浏览器能力探测在 JS 侧完成，结果填入 Capabilities 传入。
    /// </summary>
    public static class Caps
    {
        public static string BuildNameText(BuildName build)
        {
            switch (build)
            {
                case BuildName.ThreadsSimd: return "threads-simd";
                case BuildName.SingleSimd: return "single-simd";
                default: return "single-nosimd";
            }
        }

        public static BuildName ParseBuildName(string? value)
        {
            switch (value)
            {
                case "threads-simd": return BuildName.ThreadsSimd;
                case "single-simd": return BuildName.SingleSimd;
                case "single-nosimd": return BuildName.SingleNoSimd;
                default: return BuildName.ThreadsSimd;
            }
        }

        public static string BuildLabel(BuildName build)
        {
            switch (build)
            {
                case BuildName.ThreadsSimd: return "线程 + SIMD";
                case BuildName.SingleSimd: return "单线程 + SIMD";
                default: return "兼容模式（无 SIMD）";
            }
        }

        public static BuildName ChooseBuild(Capabilities capabilities, string requested = "auto",
            ICollection<BuildName>? available = null)
        {
            if (!capabilities.WebAssembly)
                throw new PikafishError("This browser does not support WebAssembly.", EngineErrorCode.UnsupportedEnv);
            if (!capabilities.SharedArrayBuffer || !capabilities.CrossOriginIsolated)
                throw new PikafishError(
                    "Pikafish requires cross-origin isolation (COOP/COEP) and SharedArrayBuffer.",
                    EngineErrorCode.BuildUnavailable);

            bool IsAvailable(BuildName b)
            {
                return available == null || available.Count == 0 || available.Contains(b);
            }
            BuildName[] order = requested != null && requested != "auto"
                ? new[]
                {
                    ParseBuildName(requested),
                    BuildName.ThreadsSimd,
                    BuildName.SingleSimd,
                    BuildName.SingleNoSimd,
                }
                : capabilities.Simd
                    ? new[] { BuildName.ThreadsSimd, BuildName.SingleSimd, BuildName.SingleNoSimd }
                    : new[] { BuildName.SingleNoSimd };

            foreach (BuildName build in order)
            {
                if (!IsAvailable(build)) continue;
                if (build != BuildName.SingleNoSimd && !capabilities.Simd) continue;
                return build;
            }
            throw new PikafishError("No compatible engine build is available.", EngineErrorCode.BuildUnavailable);
        }

        public static int RecommendedThreads(Capabilities capabilities)
        {
            int memory = capabilities.DeviceMemory ?? 8;
            int cores = capabilities.HardwareConcurrency;
            if (memory <= 4) return Math.Min(2, cores);
            return Math.Max(1, Math.Min(4, cores - 1));
        }

        public static int ClampThreads(int? value, Capabilities capabilities, BuildName build)
        {
            if (build != BuildName.ThreadsSimd) return 1;
            int requested = value.HasValue && value.Value != 0 ? value.Value : RecommendedThreads(capabilities);
            return Math.Max(1, Math.Min(8, requested));
        }

        public static int RecommendedHash(Capabilities capabilities, BuildName build)
        {
            int memory = capabilities.DeviceMemory ?? 8;
            if (build != BuildName.ThreadsSimd) return memory <= 4 ? 16 : 32;
            return memory <= 4 ? 16 : 64;
        }

        public static int ClampHash(int? value, Capabilities capabilities, BuildName build)
        {
            int requested = value.HasValue && value.Value != 0 ? value.Value : RecommendedHash(capabilities, build);
            int memory = capabilities.DeviceMemory ?? 8;
            int max = memory <= 2 ? 32 : memory <= 4 ? 64 : build == BuildName.ThreadsSimd ? 256 : 128;
            return Math.Max(1, Math.Min(max, requested));
        }

        public static (string Name, Dictionary<BuildName, BuildAssets>? Builds, string? NetUrl, string? NetSha256)
            ResolveVariant(EngineOptions options)
        {
            string name = options.Variant ?? "default";
            if (options.Variants == null || !options.Variants.TryGetValue(name, out EngineVariant? variant) || variant == null)
            {
                return (name, options.Builds, options.NetUrl, options.NetSha256);
            }
            return (
                name,
                variant.Builds ?? options.Builds,
                variant.NetUrl ?? options.NetUrl,
                variant.NetSha256 ?? options.NetSha256);
        }
    }
}
