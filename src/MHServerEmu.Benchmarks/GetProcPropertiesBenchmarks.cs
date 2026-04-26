using System.Text.Json;
using BenchmarkDotNet.Attributes;
using MHServerEmu.Core.Memory;
using MHServerEmu.Games.Entities;
using MHServerEmu.Games.GameData;
using MHServerEmu.Games.Properties;

namespace MHServerEmu.Benchmarks;

[InProcess]
[MemoryDiagnoser]
public class GetProcPropertiesBenchmarks
{
    public static IEnumerable<string> DumpNames()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "PropertyDumps");
        if (!Directory.Exists(dir))
            return Array.Empty<string>();
        return Directory.EnumerateFiles(dir, "*.json")
                        .Select(Path.GetFileNameWithoutExtension)
                        .OrderBy(n => n);
    }

    [ParamsSource(nameof(DumpNames))]
    public string DumpName { get; set; }

    private PropertyCollection _props;

    [GlobalSetup]
    public void Setup()
    {
        // PakFileSystem must be initialized before GameDatabase tries to load anything
        if (PakFileSystem.Instance.Initialize() == false)
            throw new InvalidOperationException("Failed to initialize PakFileSystem - .sip files missing or corrupt");

        // Now safe to touch GameDatabase
        var _ = GameDatabase.PropertyInfoTable;

        string path = Path.Combine(AppContext.BaseDirectory, "PropertyDumps", DumpName + ".json");
        _props = LoadPropertyCollection(path);
    }

    [Benchmark(Baseline = true)]
    public void Original()
    {
        var result = GetProcProperties_Original(_props);
        result?.Dispose();
    }

    [Benchmark]
    public void EarlyExit()
    {
        var result = GetProcProperties_New(_props);
        result?.Dispose();
    }

    private static PropertyCollection LoadPropertyCollection(string path)
    {
        string json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);

        var dest = new PropertyCollection();
        var properties = doc.RootElement.GetProperty("properties");

        foreach (var entry in properties.EnumerateArray())
        {
            // The "id" field was written as a hex string like "00000000DEADBEEF"
            string idHex = entry.GetProperty("id").GetString();
            ulong rawId = ulong.Parse(idHex, System.Globalization.NumberStyles.HexNumber);

            long rawValue = entry.GetProperty("value").GetInt64();

            var id = new PropertyId(rawId);
            PropertyValue value = default;
            value.RawLong = rawValue;

            dest[id] = value;
        }

        return dest;
    }

    private static PropertyCollection GetProcProperties_Original(PropertyCollection source)
    {
        var destination = ObjectPoolManager.Instance.Get<PropertyCollection>();
        foreach (var propertyEnum in Property.ProcPropertyTypesAll)
            destination.CopyPropertyRange(source, propertyEnum);
        destination.CopyProperty(source, PropertyEnum.CharacterLevel);
        return destination;
    }

    private static PropertyCollection GetProcProperties_New(PropertyCollection source)
    {
        if (source.HasPropertyInRange(Property.ProcPropertyTypesAll) == false)
            return null;

        var destination = ObjectPoolManager.Instance.Get<PropertyCollection>();
        foreach (var propertyEnum in Property.ProcPropertyTypesAll)
            destination.CopyPropertyRange(source, propertyEnum);
        destination.CopyProperty(source, PropertyEnum.CharacterLevel);
        return destination;
    }
}