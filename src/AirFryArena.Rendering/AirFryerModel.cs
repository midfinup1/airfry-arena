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

        var body = ReadMesh("AirFryerBody");
        // В GLB цифры «180» сделаны из треугольников. Убираем их с дисплея,
        // оставляя знак градуса и C. Текущую температуру рисуем отдельно.
        const int triangle = 3 * 9;
        int end = 0;
        for (int i = 0; i < body.Length; i += triangle)
        {
            if (body[i] is > -.5f and < .21f && body[i + 1] > 2.6f && body[i + 2] > 1.37f)
                continue;
            if (end != i) Array.Copy(body, i, body, end, triangle);
            end += triangle;
        }
        Array.Resize(ref body, end);
        // Плавно сужаем верх корпуса к крышке, сохраняя плоскость дисплея.
        for (int i = 0; i < body.Length; i += 9)
        {
            float t = Math.Clamp((body[i + 1] - 3.06f) / .34f, 0, 1);
            if (t <= 0) continue;
            float scale = 1 - .085f * t * t;
            float ny = body[i + 4] * scale + .5f * t * (body[i] * body[i + 3] + body[i + 2] * body[i + 5]);
            body[i + 4] = ny;
            body[i] *= scale;
            body[i + 2] *= scale;
        }
        return (body, ReadMesh("SlidingBasket"));
    }

    // Семь сегментов расположены сверху вниз, слева направо.
    // Координаты заданы относительно центра цифры в плоскости дисплея.
    public static float[] Digit(int number)
    {
        string[] digits = ["abcefg", "cf", "acdeg", "acdfg", "bcdf",
            "abdfg", "abdefg", "acf", "abcdefg", "abcdfg"];
        var vertices = new List<float>();
        void Point(float x, float y) =>
            vertices.AddRange([x, y, 0, 0, 0, 1, 1, .61f, .29f]);
        void Segment(char id, float x, float y, bool vertical)
        {
            if (!digits[number].Contains(id)) return;
            float w = vertical ? .018f : .062f;
            float h = vertical ? .062f : .018f;
            Point(x-w, y-h); Point(x+w, y-h); Point(x+w, y+h);
            Point(x-w, y-h); Point(x+w, y+h); Point(x-w, y+h);
        }
        Segment('a', 0, .145f, false);
        Segment('b', -.0725f, .0725f, true);
        Segment('c',  .0725f, .0725f, true);
        Segment('d', 0, 0, false);
        Segment('e', -.0725f, -.0725f, true);
        Segment('f',  .0725f, -.0725f, true);
        Segment('g', 0, -.145f, false);
        return vertices.ToArray();
    }
}
