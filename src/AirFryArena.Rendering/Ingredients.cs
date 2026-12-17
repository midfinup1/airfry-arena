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
            case FoodKind.Chicken:
                shape.Oval(new(-.045f, 0, -.09f), new(.21f, .155f, .245f));
                shape.Oval(new(.015f, 0, .06f), new(.135f, .12f, .19f));
                break;
            case FoodKind.Potato:
                for (int i = -1; i <= 1; i++)
                    shape.Oval(new(i * .15f, 0, i * .04f), new(.077f, .085f, .27f), 1 - .06f * (i + 1), i * .16f);
                break;
            case FoodKind.Broccoli:
                shape.Oval(new(0, 0, .105f), new(.084f, .078f, .225f), 1.28f);
                for (int i = 0; i < 9; i++)
                {
                    float angle = i * 2.4f;
                    float radius = MathF.Sqrt(i) * .063f;
                    shape.Oval(new(radius * MathF.Cos(angle), .06f - radius * .4f, -.092f + radius * MathF.Sin(angle)),
                        new(.112f, .125f, .112f), .85f + i % 3 * .11f);
                }
                break;
        }
        return shape._vertices.ToArray();
    }

    public static float[] Bone()
    {
        var shape = new Ingredients();
        shape.Oval(new(.06f, 0, .22f), new(.052f, .05f, .11f));
        foreach (float x in new[] { .03f, .095f })
            shape.Oval(new(x, 0, .31f), new(.054f, .06f, .057f));
        return shape._vertices.ToArray();
    }

    public static float[] Ring()
    {
        var shape = new Ingredients();
        for (int i = 0; i < 48; i++)
        {
            void Point(int index, float radius)
            {
                float angle = MathF.Tau * index / 48;
                shape.Vertex(new(radius * MathF.Cos(angle), 0, 1.28f * radius * MathF.Sin(angle)), Vector3.UnitY, 1);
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

    private void Oval(Vector3 center, Vector3 radius, float brightness = 1, float tilt = 0)
    {
        var rotation = Matrix4x4.CreateRotationY(tilt);
        void Point(int x, int y)
        {
            float a = x * MathF.Tau / 16;
            float b = y * MathF.PI / 10;
            var unit = new Vector3(MathF.Cos(a) * MathF.Sin(b), MathF.Cos(b), MathF.Sin(a) * MathF.Sin(b));
            Vertex(center + Vector3.Transform(unit * radius, rotation),
                Vector3.Normalize(Vector3.Transform(unit / radius, rotation)), brightness);
        }

        for (int y = 0; y < 10; y++)
        for (int x = 0; x < 16; x++)
        {
            Point(x, y);
            Point(x + 1, y);
            Point(x, y + 1);
            Point(x, y + 1);
            Point(x + 1, y);
            Point(x + 1, y + 1);
        }
    }

    private void Vertex(Vector3 point, Vector3 normal, float brightness)
    {
        _vertices.AddRange([point.X, point.Y, point.Z, normal.X, normal.Y, normal.Z, brightness, brightness, brightness]);
    }
}
