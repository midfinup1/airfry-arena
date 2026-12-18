using System.Numerics;

namespace AirFryArena.Rendering;

public enum FoodKind { Chicken, Potato, Broccoli }

public readonly record struct Portion(Guid Id, FoodKind Kind, Vector3 Color, float Crust, bool Flipped);

internal sealed class Ingredients
{
    private readonly List<float> _vertices = [];

    public static float[] Create(FoodKind kind)
    {
        var shape = new Ingredients();
        switch (kind)
        {
            case FoodKind.Chicken: shape.Drumstick(); break;
            case FoodKind.Potato: shape.Wedges(); break;
            case FoodKind.Broccoli: shape.Broccoli(); break;
        }
        return shape._vertices.ToArray();
    }

    private void Drumstick()
    {
        // Поперечные сечения от мясистой части голени к суставу.
        Surface(36, 36, (angle, t) =>
        {
            float roll = MathF.Sin(MathF.PI * t);
            float width = .24f * MathF.Sqrt(Math.Max(0, roll)) * (1.32f - 1.15f * t);
            float fold = MathF.Sin(3 * angle + 5 * t) + .55f * MathF.Cos(7 * angle - 12 * t);
            float radius = width * (1 + .055f * fold) + .032f * t * t;
            float x = -.065f + .17f * t * t + .025f * MathF.Sin(6 * t);
            var position = new Vector3(x + radius * MathF.Cos(angle),
                .72f * radius * MathF.Sin(angle) - .035f * t, -.335f + .61f * t);
            var skin = Vector3.Lerp(new(1, .77f, .74f), new(1, 1.02f, .94f),
                .48f + .28f * MathF.Sin(2 * angle + 7 * t) + .12f * fold);
            return (position, skin);
        });
    }

    public static float[] Bone()
    {
        var shape = new Ingredients();
        var ivory = new Vector3(.94f, .89f, .8f);
        shape.Bud(new(.101f, -.032f, .27f), new(.036f, .036f, .08f), ivory);
        shape.Bud(new(.077f, -.031f, .316f), new(.042f, .041f, .038f), ivory);
        shape.Bud(new(.131f, -.03f, .32f), new(.035f, .038f, .035f), ivory);
        return shape._vertices.ToArray();
    }

    private void Wedges()
    {
        // Две плоскости среза сходятся у гребня. По дуге снизу остаётся кожура.
        Vector2[] outline = [new(.08f, -.026f), new(.073f, -.002f), new(.012f, .085f),
            new(-.008f, .088f), new(-.074f, -.005f), new(-.08f, -.03f),
            new(-.064f, -.049f), new(-.025f, -.062f), new(.026f, -.062f), new(.067f, -.048f)];
        for (int i = -1; i <= 1; i++)
        {
            var rotation = Matrix4x4.CreateRotationZ(i == 0 ? -.94f : .82f) *
                Matrix4x4.CreateRotationY(i * .135f + .035f);
            Surface(outline.Length, 22, (angle, t) =>
            {
                int index = (int)MathF.Round(angle * outline.Length / MathF.Tau) % outline.Length;
                var point = outline[index];
                float taper = MathF.Pow(Math.Max(0, MathF.Sin(MathF.PI * t)), .32f);
                float width = taper * (1 + .06f * MathF.Sin(t * 11 + i));
                var local = new Vector3(point.X * width, point.Y * taper, (t - .5f) * (.59f - .045f * i));
                var position = Vector3.Transform(local, rotation) + new Vector3(i * .17f, 0, i == 0 ? -.035f : .034f);
                var color = index >= 5 || index == 0 ? new Vector3(.71f, .49f, .29f) : new Vector3(1, .98f, .88f);
                return (position, color);
            });
        }
    }

    private void Broccoli()
    {
        var stem = new Vector3(1.18f, .94f, 1.16f);
        Surface(16, 12, (a, t) =>
        {
            float radius = (.087f - .024f * t) * (1 + .05f * MathF.Cos(7 * a));
            if (t == 1) radius = 0;
            return (new Vector3(radius * MathF.Cos(a), radius * MathF.Sin(a), .012f + .34f * t),
                t == 1 ? stem * 1.32f : stem);
        });

        var random = new Random(87);
        for (int i = 0; i < 13; i++)
        {
            float angle = i * 2.4f;
            float radius = .16f * MathF.Sqrt(i / 12f);
            var tip = new Vector3(radius * MathF.Cos(angle), .025f * MathF.Sin(i * 3.7f),
                -.092f + radius * MathF.Sin(angle));
            Surface(8, 3, (a, t) =>
            {
                var center = Vector3.Lerp(new(0, 0, .215f), tip, t);
                return (center + new Vector3(.052f * MathF.Cos(a), .048f * MathF.Sin(a), .025f * MathF.Cos(a)), stem * .88f);
            });
            float height = .13f - .34f * radius;
            var green = new Vector3(.61f, .77f, .71f) * (.84f + .23f * random.NextSingle());
            Bud(tip, new(.088f, height, .087f), green * .77f);
            for (int j = 0; j < 32; j++)
            {
                float y = (j + .5f) / 16 - 1;
                float spread = .081f * MathF.Sqrt(1 - y * y);
                var offset = new Vector3(spread * MathF.Cos(j * 2.4f), height * y, spread * MathF.Sin(j * 2.4f));
                float size = .022f + .016f * random.NextSingle();
                Bud(tip + offset, new(size), green * (.87f + .38f * random.NextSingle()), 6);
            }
        }
    }

    private void Bud(Vector3 center, Vector3 radius, Vector3 color, int sides = 12)
    {
        Surface(sides, sides / 2, (angle, t) =>
        {
            float ring = MathF.Sin(MathF.PI * t);
            var unit = new Vector3(ring * MathF.Cos(angle), ring * MathF.Sin(angle), -MathF.Cos(MathF.PI * t));
            return (center + radius * unit, color);
        });
    }

    // Нормали вычисляются по соседним точкам поверхности, включая шов между секторами.
    private void Surface(int sides, int rows, Func<float, float, (Vector3 Point, Vector3 Color)> sample)
    {
        var grid = new (Vector3 Point, Vector3 Color)[rows + 1, sides];
        var normals = new Vector3[rows + 1, sides];
        for (int row = 0; row <= rows; row++)
        for (int col = 0; col < sides; col++)
            grid[row, col] = sample(MathF.Tau * col / sides, (float)row / rows);

        for (int row = 0; row <= rows; row++)
        for (int col = 0; col < sides; col++)
        {
            var across = grid[row, (col + 1) % sides].Point - grid[row, (col + sides - 1) % sides].Point;
            var along = grid[Math.Min(rows, row + 1), col].Point - grid[Math.Max(0, row - 1), col].Point;
            var normal = Vector3.Cross(across, along);
            normals[row, col] = normal.LengthSquared() > 1e-16f
                ? Vector3.Normalize(normal) : (row == 0 ? -Vector3.UnitZ : Vector3.UnitZ);
        }

        void Emit(int row, int col)
        {
            var vertex = grid[row, col];
            Vertex(vertex.Point, normals[row, col], vertex.Color);
        }

        for (int row = 0; row < rows; row++)
        for (int col = 0; col < sides; col++)
        {
            int next = (col + 1) % sides;
            Emit(row, col);
            Emit(row, next);
            Emit(row + 1, col);
            Emit(row + 1, col);
            Emit(row, next);
            Emit(row + 1, next);
        }
    }

    public static float[] Ring()
    {
        var shape = new Ingredients();
        for (int i = 0; i < 48; i++)
        {
            void Point(int index, float radius)
            {
                float angle = MathF.Tau * index / 48;
                shape.Vertex(new(radius * MathF.Cos(angle), 0, 1.28f * radius * MathF.Sin(angle)), Vector3.UnitY, Vector3.One);
            }
            Point(i, .268f);
            Point(i, .29f);
            Point(i + 1, .29f);
            Point(i, .268f);
            Point(i + 1, .29f);
            Point(i + 1, .268f);
        }
        return shape._vertices.ToArray();
    }

    private void Vertex(Vector3 point, Vector3 normal, Vector3 color)
    {
        _vertices.AddRange([point.X, point.Y, point.Z, normal.X, normal.Y, normal.Z, color.X, color.Y, color.Z]);
    }
}
