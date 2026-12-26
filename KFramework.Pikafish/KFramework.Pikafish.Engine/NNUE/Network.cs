// 移植自 Pikafish/src/nnue/network.h、network.cpp 与 misc.cpp::read_compressed_nnue
// 支持 zstd 压缩权重流式解压、完整头/架构哈希校验、层栈映射与运行时热替换（权重可更新）。
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using ZstdSharp;
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.NNUE;

public sealed class Network
{
    /// <summary>期望的权重文件头哈希，由各组件架构哈希组合而成。</summary>
    public static readonly uint ExpectedHeaderHash;

    /// <summary>当前加载的特征变换器实例。</summary>
    public FeatureTransformer FeatureTransformer = null!;
    /// <summary>按存储层栈索引排列的各前向网络。</summary>
    public NetworkArchitecture[] NetworkStacks = null!;
    /// <summary>来自权重文件的原始层栈到实际层栈映射表。</summary>
    public ushort[] LayerStackFallback = new ushort[NnueCommon.RawLayerStacks];
    /// <summary>压缩后的层栈索引表。</summary>
    public ushort[] LayerStackIndex = new ushort[NnueCommon.RawLayerStacks];
    /// <summary>权重文件中实际存储的层栈数量。</summary>
    public uint StoredLayerStacks;
    /// <summary>网络是否已完成加载初始化。</summary>
    public bool IsInitialized;

    // 静态构造函数：组合特征变换器、网络架构与层栈表的哈希得到文件头期望哈希。
    static Network()
    {
        ExpectedHeaderHash = FeatureTransformer.GetHashValue()
                           ^ NetworkArchitecture.GetHashValue()
                           ^ NnueCommon.LayerStackTableHash;
    }

    /// <summary>按双方车、马炮数量划分层栈的查找表。</summary>
    public static readonly byte[,,,] LayerStackBuckets = CreateLayerStackBuckets();

    // 构造层栈分桶表，依据双方车与马炮数量映射到 32 个层栈之一。
    private static byte[,,,] CreateLayerStackBuckets()
    {
        var v = new byte[3, 3, 5, 5];
        for (byte usRook = 0; usRook <= 2; ++usRook)
            for (byte oppRook = 0; oppRook <= 2; ++oppRook)
                for (byte usNC = 0; usNC <= 4; ++usNC)
                    for (byte oppNC = 0; oppNC <= 4; ++oppNC)
                        v[usRook, oppRook, usNC, oppNC] = usRook == oppRook
                            ? (byte)(usRook * 8 + (usNC == oppNC ? 4 : 0) + Math.Min((usNC + oppNC) / 2, 3))
                            : usRook == 2 && oppRook == 1 ? (byte)(24 + (usNC + oppNC >= 4 ? 1 : 0))
                            : usRook == 1 && oppRook == 2 ? (byte)(26 + (usNC + oppNC >= 4 ? 1 : 0))
                            : usRook > 0 && oppRook == 0 ? (byte)(28 + (usNC + oppNC >= 4 ? 1 : 0))
                            : (byte)(30 + (usNC + oppNC >= 4 ? 1 : 0));
        return v;
    }

    /// <summary>解压 zstd（或直接读取原始字节）并解析 NNUE 权重。</summary>
    public static Network LoadFromFile(string path)
    {
        byte[] compressed = System.IO.File.ReadAllBytes(path);
        return LoadFromBytes(compressed);
    }

    /// <summary>从字节内容加载网络（自动识别 zstd 压缩）。</summary>
    public static Network LoadFromBytes(ReadOnlySpan<byte> fileBytes)
    {
        byte[] raw = DecompressIfNeeded(fileBytes);
        return ParseRaw(raw);
    }

    // 检测 zstd 帧魔数并解压，否则原样返回字节数组。
    private static byte[] DecompressIfNeeded(ReadOnlySpan<byte> data)
    {
        // zstd 帧魔数：28 B5 2F FD
        if (data.Length >= 4 && data[0] == 0x28 && data[1] == 0xB5 && data[2] == 0x2F && data[3] == 0xFD)
        {
            using var input = new MemoryStream(data.ToArray(), writable: false);
            using var decompressor = new DecompressionStream(input);
            using var output = new MemoryStream();
            decompressor.CopyTo(output);
            return output.ToArray();
        }
        return data.ToArray();
    }

    /// <summary>解析解压后的原始权重并校验文件头哈希与长度。</summary>
    public static Network ParseRaw(ReadOnlySpan<byte> raw)
    {
        var net = new Network { IsInitialized = true };
        if (!net.ReadParameters(raw))
            throw new InvalidDataException("NNUE 权重头、哈希或参数长度校验失败。");
        return net;
    }

    // 读取并校验 12 字节头部（版本号、哈希值与描述长度）。
    private bool ReadHeader(ReadOnlySpan<byte> data, ref int offset, out uint hashValue)
    {
        hashValue = 0;
        if (offset + 12 > data.Length) return false;
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
        hashValue = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 8, 4));
        offset += 12;
        if (version != NnueCommon.Version) return false;
        if (size > data.Length - (uint)offset) return false;
        offset += (int)size;
        return true;
    }

    // 读取层栈表、特征变换器与各层栈参数，并校验全部哈希与长度。
    private bool ReadParameters(ReadOnlySpan<byte> data)
    {
        int offset = 0;
        if (!ReadHeader(data, ref offset, out uint hashValue)) return false;
        if (hashValue != ExpectedHeaderHash) return false;
        if (offset + 12 > data.Length) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4)) != NnueCommon.LayerStackTableHash)
            return false;
        offset += 4;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4)) != NnueCommon.RawLayerStacks)
            return false;
        offset += 4;
        StoredLayerStacks = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
        offset += 4;
        if (StoredLayerStacks == 0 || StoredLayerStacks > NnueCommon.LayerStacks) return false;
        if (offset + LayerStackFallback.Length * 2 > data.Length) return false;
        for (int i = 0; i < LayerStackFallback.Length; ++i)
        {
            LayerStackFallback[i] = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
            offset += 2;
            if (LayerStackFallback[i] >= NnueCommon.RawLayerStacks) return false;
        }

        uint stored = 0;
        for (uint s = 0; s < NnueCommon.RawLayerStacks; ++s)
            if (LayerStackFallback[s] == s)
                LayerStackIndex[s] = (ushort)(stored++);
        if (stored != StoredLayerStacks) return false;
        for (uint s = 0; s < NnueCommon.RawLayerStacks; ++s)
        {
            ushort f = LayerStackFallback[s];
            if (LayerStackFallback[f] != f) return false;
            LayerStackIndex[s] = LayerStackIndex[f];
        }

        uint ftHash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
        offset += 4;
        if (ftHash != FeatureTransformer.GetHashValue()) return false;
        FeatureTransformer = new FeatureTransformer();
        FeatureTransformer.ReadParameters(data, ref offset);

        NetworkStacks = new NetworkArchitecture[StoredLayerStacks];
        for (int i = 0; i < NetworkStacks.Length; ++i)
        {
            // 与 C++ Detail::read_parameters(stream, network[i]) 一致：每个层栈前都有独立架构哈希头。
            if (offset + 4 > data.Length) return false;
            uint archHash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
            offset += 4;
            if (archHash != NetworkArchitecture.GetHashValue()) return false;
            NetworkStacks[i] = new NetworkArchitecture();
            NetworkStacks[i].ReadParameters(data, ref offset);
        }
        return offset == data.Length;
    }

    /// <summary>根据当前局面的子力配置返回应使用的层栈索引。</summary>
    public int LayerStack(Position pos)
    {
        Color us = pos.SideToMove;
        byte usRook = (byte)Math.Min(2, pos.Count(us, PieceType.Rook));
        byte oppRook = (byte)Math.Min(2, pos.Count(us.Flip(), PieceType.Rook));
        byte usNC = (byte)Math.Min(4, pos.Count(us, PieceType.Knight) + pos.Count(us, PieceType.Cannon));
        byte oppNC = (byte)Math.Min(4, pos.Count(us.Flip(), PieceType.Knight) + pos.Count(us.Flip(), PieceType.Cannon));
        return LayerStackIndex[LayerStackBuckets[usRook, oppRook, usNC, oppNC]];
    }

    /// <summary>对局面执行完整 NNUE 评估，返回缩放后的分值。</summary>
    public int Evaluate(Position pos, AccumulatorStack accumulatorStack, AccumulatorCaches cache)
    {
        Span<byte> transformed = stackalloc byte[FeatureTransformer.BufferSize];
        NnzInfo nnz = default;
        int bucket = LayerStack(pos);
        FeatureTransformer.Transform(pos, accumulatorStack, cache, transformed, ref nnz);
        return NetworkStacks[bucket].Propagate(transformed, nnz);
    }

    /// <summary>依次计算所有层栈的输出分值，用于调试追踪。</summary>
    public int[] TraceEvaluate(Position pos, AccumulatorStack accumulatorStack, AccumulatorCaches cache)
    {
        Span<byte> transformed = stackalloc byte[FeatureTransformer.BufferSize];
        NnzInfo nnz = default;
        FeatureTransformer.Transform(pos, accumulatorStack, cache, transformed, ref nnz);
        var result = new int[StoredLayerStacks];
        for (int b = 0; b < result.Length; ++b)
            result[b] = NetworkStacks[b].Propagate(transformed, nnz);
        return result;
    }

    /// <summary>计算整个网络（特征变换器、层栈映射与各层栈）的内容哈希。</summary>
    public ulong GetContentHash()
    {
        if (!IsInitialized) return 0;
        ulong h = 0;
        HashUtil.Combine(ref h, FeatureTransformer.GetContentHash());
        foreach (ushort f in LayerStackFallback) HashUtil.Combine(ref h, f);
        for (uint i = 0; i < StoredLayerStacks; ++i) HashUtil.Combine(ref h, NetworkStacks[i].GetContentHash());
        return h;
    }
}

/// <summary>
/// 网络权重容器：支持训练后热替换，保证评估期间读取的是一致的不可变 Network 快照。
/// </summary>
public sealed class NetworkManager
{
    // 当前生效的网络实例，通过原子读写支持热替换。
    private Network? _current;
    /// <summary>当前网络对应的权重文件路径或标识。</summary>
    public string? EvalFilePath { get; private set; }
    /// <summary>线程安全地获取当前已加载的网络。</summary>
    public Network? Current
    {
        get
        {
            return Volatile.Read(ref _current);
        }
    }

    /// <summary>从文件加载网络并原子替换当前实例。</summary>
    public bool Load(string evalFilePath)
    {
        Network loaded = Network.LoadFromFile(evalFilePath);
        Volatile.Write(ref _current, loaded);
        EvalFilePath = evalFilePath;
        return true;
    }

    /// <summary>尝试从字节流加载网络并热替换，解析失败时返回 false。</summary>
    public bool TryLoad(ReadOnlySpan<byte> zstdBytes, string tag = "reloaded")
    {
        try
        {
            Network loaded = Network.LoadFromBytes(zstdBytes);
            Volatile.Write(ref _current, loaded);
            EvalFilePath = tag;
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>获取当前网络，未加载时抛出异常。</summary>
    public Network Require()
    {
        Network? net = Volatile.Read(ref _current);
        if (net == null)
            throw new InvalidOperationException("NNUE 网络尚未加载，请先调用 Load(evalFilePath)。");
        return net;
    }
}
