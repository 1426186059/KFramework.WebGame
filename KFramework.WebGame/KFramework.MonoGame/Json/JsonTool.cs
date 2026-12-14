using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace KFramework.MonoGame
{
    [JsonSerializable(typeof(AssetBundleManifest))]
    [JsonSerializable(typeof(BundlePackage))]
    [JsonSerializable(typeof(AssetBundleContent))]
    [JsonSerializable(typeof(AssetBundleEntry))]
    [JsonSerializable(typeof(List<BundlePackage>))]
    [JsonSerializable(typeof(List<AssetBundleEntry>))]
    [JsonSerializable(typeof(List<string>))]

    // WebGPU 跨 JS 边界的描述对象（AOT 下必须走源生成，禁止反射序列化）。
    [JsonSerializable(typeof(WebGpuPipelineDescriptor))]
    [JsonSerializable(typeof(WebGpuSamplerDescriptor))]
    [JsonSerializable(typeof(WebGpuBindGroupDescriptor))]
    [JsonSerializable(typeof(WebGpuBindGroupLayoutDescriptor))]
    [JsonSerializable(typeof(WebGpuBindGroupLayoutEntryDescriptor))]
    [JsonSerializable(typeof(WebGpuBufferBindingLayoutDescriptor))]
    [JsonSerializable(typeof(WebGpuTextureBindingLayoutDescriptor))]
    [JsonSerializable(typeof(WebGpuSamplerBindingLayoutDescriptor))]
    [JsonSerializable(typeof(WebGpuStorageTextureBindingLayoutDescriptor))]

    [JsonSourceGenerationOptions(
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    internal sealed partial class AppJsonContext : JsonSerializerContext
    {
        //这是Json 源产生器 
    }

    //专门为 AOT 设计的 Json 工具类
    public static class JsonTool
    {
        public static string ToJson<T>(T value, JsonTypeInfo<T> A)
        {
            return JsonSerializer.Serialize(value, A);
        }

        public static T? FromJson<T>(string json, JsonTypeInfo<T> A)
        {
            return JsonSerializer.Deserialize(json, A);
        }
    }
}
