using System.Text.Json;

namespace AirFryArena.Rendering;

// Модель команды хранит треугольники без индексов. Каждая вершина — три вектора float3.
internal static class AirFryerModel
{
    public static (float[] Body, float[] Basket) Load()
    {
        using var stream = typeof(AirFryerModel).Assembly.GetManifestResourceStream("airfryer.glb")
            ?? throw new FileNotFoundException("Ресурс airfryer.glb отсутствует");
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt32() != 0x46546C67 || reader.ReadInt32() != 2 || reader.ReadInt32() != stream.Length)
            throw new InvalidDataException("Ожидается модель GLB 2.0");

        int jsonLength = reader.ReadInt32();
        if (reader.ReadUInt32() != 0x4E4F534A) throw new InvalidDataException("Отсутствует JSON");
        using var document = JsonDocument.Parse(reader.ReadBytes(jsonLength));
        var root = document.RootElement;
        int length = reader.ReadInt32();
        if (reader.ReadUInt32() != 0x004E4942) throw new InvalidDataException("Отсутствует BIN");
        long start = stream.Position;

        float[] ReadMesh(string name)
        {
            var mesh = root.GetProperty("meshes").EnumerateArray().Single(m => m.GetProperty("name").GetString() == name);
            var primitive = mesh.GetProperty("primitives").EnumerateArray().Single();
            var attributes = primitive.GetProperty("attributes");
            var accessors = root.GetProperty("accessors");
            var position = accessors[attributes.GetProperty("POSITION").GetInt32()];
            int index = position.GetProperty("bufferView").GetInt32();
            var view = root.GetProperty("bufferViews")[index];
            int count = position.GetProperty("count").GetInt32();
            int offset = view.GetProperty("byteOffset").GetInt32();
            int bytes = checked(count * 36);
            if (primitive.TryGetProperty("indices", out _) || primitive.GetProperty("mode").GetInt32() != 4 ||
                view.GetProperty("byteStride").GetInt32() != 36 || offset < 0 || bytes > length - offset)
                throw new InvalidDataException(name);
            foreach (var (key, expected) in new[] { ("POSITION", 0), ("NORMAL", 12), ("COLOR_0", 24) })
            {
                var field = accessors[attributes.GetProperty(key).GetInt32()];
                if (field.GetProperty("bufferView").GetInt32() != index || field.GetProperty("byteOffset").GetInt32() != expected ||
                    field.GetProperty("componentType").GetInt32() != 5126 || field.GetProperty("type").GetString() != "VEC3" ||
                    field.GetProperty("count").GetInt32() != count)
                    throw new InvalidDataException(key);
            }
            stream.Position = start + offset;
            var data = new float[count * 9];
            stream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()));
            return data;
        }

        return (ReadMesh("AirFryerBody"), ReadMesh("SlidingBasket"));
    }
}
