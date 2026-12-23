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
    public static readonly uint ExpectedHeaderHash;

    public FeatureTransformer FeatureTransformer = null!;
    public NetworkArchitecture[] NetworkStacks = null!;
    public ushort[] LayerStackFallback = new ushort[NnueCommon.RawLayerStacks];
    public ushort[] LayerStackIndex = new ushort[NnueCommon.RawLayerStacks];
    public uint StoredLayerStacks;
    public bool IsInitialized;

    static Network()
    {
        ExpectedHeaderHash = FeatureTransformer.GetHashValue()
                           ^ NetworkArchitecture.GetHashValue()
                           ^ NnueCommon.LayerStackTableHash;
    }

    public static readonly byte[,,,] LayerStackBuckets = CreateLayerStackBuckets();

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

    public static Network LoadFromBytes(ReadOnlySpan<byte> fileBytes)
    {
        byte[] raw = DecompressIfNeeded(fileBytes);
        return ParseRaw(raw);
    }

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

    public static Network ParseRaw(ReadOnlySpan<byte> raw)
    {
        var net = new Network { IsInitialized = true };
        if (!net.ReadParameters(raw))
            throw new InvalidDataException("NNUE 权重头、哈希或参数长度校验失败。");
        return net;
    }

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

    public int LayerStack(Position pos)
    {
        Color us = pos.SideToMove;
        byte usRook = (byte)Math.Min(2, pos.Count(us, PieceType.Rook));
        byte oppRook = (byte)Math.Min(2, pos.Count(us.Flip(), PieceType.Rook));
        byte usNC = (byte)Math.Min(4, pos.Count(us, PieceType.Knight) + pos.Count(us, PieceType.Cannon));
        byte oppNC = (byte)Math.Min(4, pos.Count(us.Flip(), PieceType.Knight) + pos.Count(us.Flip(), PieceType.Cannon));
        return LayerStackIndex[LayerStackBuckets[usRook, oppRook, usNC, oppNC]];
    }

    public int Evaluate(Position pos, AccumulatorStack accumulatorStack, AccumulatorCaches cache)
    {
        Span<byte> transformed = stackalloc byte[FeatureTransformer.BufferSize];
        NnzInfo nnz = default;
        int bucket = LayerStack(pos);
        FeatureTransformer.Transform(pos, accumulatorStack, cache, transformed, ref nnz);
        return NetworkStacks[bucket].Propagate(transformed, nnz);
    }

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
    private Network? _current;
    public string? EvalFilePath { get; private set; }
    public Network? Current => Volatile.Read(ref _current);

    public bool Load(string evalFilePath)
    {
        Network loaded = Network.LoadFromFile(evalFilePath);
        Volatile.Write(ref _current, loaded);
        EvalFilePath = evalFilePath;
        return true;
    }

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

    public Network Require()
    {
        Network? net = Volatile.Read(ref _current);
        if (net == null)
            throw new InvalidOperationException("NNUE 网络尚未加载，请先调用 Load(evalFilePath)。");
        return net;
    }
}
