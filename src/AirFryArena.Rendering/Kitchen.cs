using System.Numerics;

namespace AirFryArena.Rendering;

// Все неподвижные детали собираются один раз в общий буфер.
internal sealed class Kitchen
{
    private readonly List<float> _vertices = [];
    private Matrix4x4 _pose = Matrix4x4.Identity;
    private static readonly Vector3 Ink = new(.045f, .055f, .07f);
    private static readonly Vector3 Brass = new(.98f, .64f, .31f);
    private static readonly Vector3 Paper = new(1, .91f, .72f);

    public const float WallZ = -4;
    private static readonly Vector3 Oak = new(.76f, .39f, .14f);
    private static readonly Vector3 Steel = new(.76f, .74f, .68f);

    public static float[] Furnish(bool preview)
    {
        var scene = new Kitchen();
        // Боковая решётка с нижней металлической кромкой.
        for (int i = 0; i < 10; i++)
        {
            float y = 2.26f + i * .092f;
            scene.Box(new(1.34f, y, .06f), new(.018f, .06f, 1.26f), Ink);
            scene.Box(new(1.35f, y - .03f, .06f), new(.014f, .012f, 1.22f), new(.42f, .45f, .5f));
        }
        // В главном меню предметы собраны ближе к грилю, чтобы освободить место для кнопок.
        scene._pose = preview ? Matrix4x4.CreateTranslation(-2.01f, .02f, .79f)
                              : Matrix4x4.CreateTranslation(-4.96f, .02f, .34f);
        scene.Basil();
        scene._pose = preview ? Matrix4x4.CreateScale(.8f) * Matrix4x4.CreateTranslation(2.65f, .02f, -.22f)
                              : Matrix4x4.CreateTranslation(3.64f, .02f, -.98f);
        scene.Shaker(Paper);
        scene._pose = preview ? Matrix4x4.CreateScale(.8f) * Matrix4x4.CreateTranslation(2.99f, .02f, -.30f)
                              : Matrix4x4.CreateTranslation(4.14f, .02f, -.88f);
        scene.Shaker(new(.23f, .115f, .07f));
        scene._pose = Matrix4x4.CreateRotationY(.5f) *
            (preview ? Matrix4x4.CreateScale(.8f) * Matrix4x4.CreateTranslation(2.13f, .02f, .93f)
                     : Matrix4x4.CreateTranslation(2.94f, .02f, .38f));
        scene.Board();
        scene._pose = preview ? Matrix4x4.CreateScale(.81f) * Matrix4x4.CreateTranslation(-5.45f, 2.64f, WallZ)
                              : Matrix4x4.CreateTranslation(-6.12f, 2.64f, WallZ);
        scene.Utensils();
        scene._pose = preview ? Matrix4x4.CreateScale(.82f) * Matrix4x4.CreateTranslation(2.04f, 2.24f, WallZ)
                              : Matrix4x4.CreateTranslation(2.42f, 1.8f, WallZ);
        scene.SpiceShelf();
        return scene._vertices.ToArray();
    }

    public static float[] Grip()
    {
        var grip = new Kitchen();
        grip.Box(new(0, 1.10f, 1.91f), new(.25f, .84f, .047f), Brass, .02f);
        grip.Box(new(0, 1.10f, 1.937f), new(.212f, .79f, .032f), Ink);
        for (int i = 0; i < 9; i++)
            grip.Box(new(0, .8f + i * .055f, 1.956f), new(.17f, .024f, .018f), new(.25f, .27f, .3f));
        grip.Box(new(0, 1.39f, 1.96f), new(.144f, .093f, .046f), Brass);
        return grip._vertices.ToArray();
    }

    private void SpiceShelf()
    {
        Box(new(0, 0, .34f), new(2.1f, .135f, .68f), Oak, .025f);
        foreach (float x in new[] { -.75f, .75f })
        {
            Box(new(x, -.21f, .045f), new(.13f, .4f, .09f), Ink);
            Box(new(x, -.11f, .28f), new(.13f, .09f, .56f), Ink);
            Round(new(x, -.32f, .095f), new(.025f), Steel);
        }

        var shelf = _pose;
        Vector3[] jars = [Paper, new(.45f, .51f, .26f), new(.98f, .49f, .1f)];
        for (int i = 0; i < jars.Length; i++)
        {
            _pose = Matrix4x4.CreateTranslation((i - 1) * .63f, .068f, .36f) * shelf;
            Lathe([new(.2f, 0), new(.24f, .045f), new(.24f, .45f),
                new(.205f, .515f), new(.205f, .55f)], jars[i]);
            Lathe([new(.21f, .55f), new(.24f, .56f), new(.24f, .68f),
                new(.21f, .695f), new(0, .695f)], Oak);
        }
        _pose = shelf;
    }

    private void Utensils()
    {
        var wall = _pose;
        foreach (float x in new[] { -1.2f, 1.2f })
        {
            Round(new(x, 0, .04f), new(.17f, .17f, .065f), Oak);
            Round(new(x, 0, .16f), new(.09f, .09f, .17f), Brass);
        }
        _pose = Matrix4x4.CreateRotationZ(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0, .23f) * wall;
        Lathe([new(.065f, -1.2f), new(.065f, 1.2f)], Brass);
        for (int i = -1; i <= 1; i++)
        {
            var hook = Matrix4x4.CreateTranslation(i * .78f, 0, .23f) * wall;
            _pose = hook;
            Round(new(0, 0, 0), new(.062f, .106f, .106f), Oak);
            Box(new(0, -.16f, .09f), new(.048f, .32f, .048f), Brass);
            Box(new(0, -.63f, .09f), new(.175f, .83f, .13f), Oak, .06f);
            Round(new(0, -.305f, .16f), new(.035f), Ink);
            Box(new(0, -1.28f, .09f), new(.08f, .53f, .052f), i == 0 ? Oak : Steel);
            if (i == -1)
            {
                // Двойной профиль чаши даёт видимую внутреннюю поверхность и ободок.
                _pose = Matrix4x4.CreateRotationX(.67f) * Matrix4x4.CreateRotationY(.5f)
                    * Matrix4x4.CreateTranslation(0, -1.66f, .27f) * hook;
                Lathe([new(0, -.26f), new(.17f, -.225f), new(.29f, -.12f),
                    new(.32f, 0), new(.29f, .012f), new(.26f, -.1f),
                    new(.145f, -.19f), new(0, -.22f)], Steel);
            }
            else if (i == 0)
            {
                Round(new(0, -1.72f, .09f), new(.25f, .39f, .09f), Oak, .4f);
            }
            else
            {
                // Промежутки между рёбрами образуют три прорези лопатки.
                Box(new(0, -1.53f, .09f), new(.54f, .14f, .07f), Steel, .03f);
                Box(new(0, -2f, .09f), new(.54f, .1f, .07f), Steel, .03f);
                for (int j = 0; j < 4; j++)
                    Box(new((j - 1.5f) * .15f, -1.775f, .09f), new(.09f, .36f, .07f), Steel);
            }
        }
        _pose = wall;
    }

    private void Board()
    {
        Vector3 maple = new(.89f, .58f, .3f);
        Box(new(0, .055f, 0), new(1.54f, .11f, .89f), maple, .05f);
        Box(new(.91f, .055f, 0), new(.48f, .105f, .23f), maple, .05f);
        for (int i = -1; i <= 1; i++)
        {
            var center = new Vector3(.38f * i, .29f, i == 0 ? -.14f : .12f);
            Round(center - new Vector3(0, .18f, 0), new(.173f, .013f, .156f), new(.43f, .19f, .06f));
            Round(center, new(.204f, .187f, .204f), i == 1 ? new(1, .41f, .035f) : new(.98f, .065f, .024f));
            for (int leaf = 0; leaf < 3; leaf++)
                Round(center + new Vector3(0, .18f, 0), new(.106f, .022f, .026f), new(.23f, .55f, .08f), leaf);
        }
    }

    private void Shaker(Vector3 color)
    {
        Lathe([new(.15f, 0), new(.183f, .04f), new(.183f, .39f), new(.13f, .52f)], color);
        Lathe([new(.143f, .51f), new(.143f, .59f), new(.105f, .65f), new(0, .67f)], Brass);
        for (int i = -1; i <= 1; i++)
            Round(new(.05f * i, .648f, .066f), new(.016f), Ink);
    }

    private void Basil()
    {
        Vector3 clay = new(.78f, .31f, .17f);
        Lathe([new(.31f, 0), new(.435f, .59f), new(.47f, .59f), new(.47f, .71f), new(.39f, .71f)], clay);
        Lathe([new(.43f, .52f), new(.439f, .566f)], Paper);
        Lathe([new(.41f, .7f), new(0, .7f)], new(.14f, .072f, .04f));
        for (int i = 0; i < 13; i++)
        {
            float a = i * 2.4f;
            float radius = .32f - .021f * i;
            float height = .93f + .065f * i;
            Vector3 stem = new(radius * MathF.Cos(a), 0, -radius * MathF.Sin(a));
            Box(stem + new Vector3(0, (height + .68f) / 2, 0), new(.025f, height - .68f, .025f), new(.24f, .48f, .1f));
            for (int j = 0; j < 2; j++)
            {
                float angle = a + j * 2.55f;
                Vector3 tip = new(.157f * MathF.Cos(angle), height + .065f, -.157f * MathF.Sin(angle));
                Round(stem + tip, new(.26f, .059f, .144f), new(.14f + i * .013f, .48f + i * .023f, .09f), angle, .48f);
            }
        }
    }

    private void Round(Vector3 center, Vector3 radii, Vector3 color, float yaw = 0, float tilt = 0)
    {
        var previous = _pose;
        _pose = Matrix4x4.CreateRotationZ(tilt) * Matrix4x4.CreateRotationY(yaw)
            * Matrix4x4.CreateTranslation(center) * previous;
        Vector2[] profile = new Vector2[11];
        for (int i = 0; i <= 10; i++)
        {
            float a = (i - 5) * MathF.PI / 10;
            profile[i] = new(MathF.Cos(a), MathF.Sin(a));
        }
        Lathe(profile, color, radii);
        _pose = previous;
    }

    // Вращаем профиль вокруг вертикальной оси, сохраняя плавные нормали.
    private void Lathe(Vector2[] profile, Vector3 color, Vector3? radii = null)
    {
        Vector3 scale = radii ?? Vector3.One;
        void Point(int row, int column)
        {
            float a = column * MathF.Tau / 20;
            Vector3 radial = new(MathF.Cos(a), 0, -MathF.Sin(a));
            var p = radial * profile[row].X + Vector3.UnitY * profile[row].Y;
            var tangent = profile[Math.Min(row + 1, profile.Length - 1)] - profile[Math.Max(0, row - 1)];
            var n = radii.HasValue ? p : radial * tangent.Y - Vector3.UnitY * tangent.X;
            Vertex(p * scale, Vector3.Normalize(n / scale), color);
        }
        for (int i = 0; i < profile.Length - 1; i++)
        for (int j = 0; j < 20; j++)
        {
            Point(i,j); Point(i,j+1); Point(i+1,j+1);
            Point(i,j); Point(i+1,j+1); Point(i+1,j);
        }
    }

    public static Matrix4x4 PlayerPose(bool preview) => Matrix4x4.CreateRotationY(.65f) *
            (preview ? Matrix4x4.CreateScale(.76f) * Matrix4x4.CreateTranslation(-1.32f, .02f, 1.97f)
                     : Matrix4x4.CreateTranslation(-2.67f, .02f, 1.26f));

    private void Player()
    {
        Vector3 mint = new(.24f, .73f, .68f);
        Box(new(0, .51f, 0), new(1.62f, 1.02f, .62f), mint, .11f);
        Box(new(0, .52f, .31f), new(1.48f, .86f, .048f), Paper);
        foreach (int side in new[] { -1, 1 })
            Box(new(side * .42f, 1.13f, 0), new(.065f, .26f, .09f), Brass);
        Box(new(0, 1.26f, 0), new(.92f, .1f, .12f), Ink);
        Disc(-.31f, .52f, .342f, .369f, Brass);
        Disc(-.31f, .52f, .352f, .337f, Ink);
        Disc(-.31f, .52f, .36f, .242f, new(.17f, .19f, .23f));
        Disc(-.31f, .52f, .37f, .118f, Ink);
        Disc(-.31f, .52f, .38f, .082f, Brass);
        Box(new(.39f, .71f, .34f), new(.51f, .26f, .05f), Ink);
        for (int i = 0; i < 8; i++)
        {
            float h = .07f + .11f * MathF.Abs(MathF.Sin(i * 1.24f));
            Box(new(.21f + .052f * i, .61f + h / 2, .37f), new(.032f, h, .012f), mint);
        }
        Disc(.395f, .335f, .36f, .175f, Ink);
        Disc(.395f, .335f, .378f, .133f, Brass);
        Box(new(.395f, .42f, .39f), new(.019f, .07f, .01f), Ink);
    }

    public static Matrix4x4 BookPose(bool preview) => Matrix4x4.CreateRotationX(-.21f) * Matrix4x4.CreateRotationY(.08f)
            * (preview ? Matrix4x4.CreateScale(.82f) * Matrix4x4.CreateTranslation(2.06f, .044f, -.26f)
                       : Matrix4x4.CreateTranslation(2.57f, .049f, -.57f));

    public static float[] BookMesh(bool preview)
    {
        var scene = new Kitchen { _pose = BookPose(preview) };
        scene.Cookbook();
        return scene._vertices.ToArray();
    }

    public static float[] PlayerMesh(bool preview)
    {
        var scene = new Kitchen { _pose = PlayerPose(preview) };
        scene.Player();
        return scene._vertices.ToArray();
    }

    private void Cookbook()
    {
        Vector3 red = new(.84f, .19f, .105f);
        Box(new(0, .84f, 0), new(1.25f, 1.63f, .21f), Paper);
        foreach (int side in new[] { -1, 1 })
            Box(new(0, .84f, side * .12f), new(1.33f, 1.68f, .04f), red);
        Box(new(-.64f, .84f, 0), new(.12f, 1.68f, .282f), new(.51f, .08f, .05f));
        Box(new(-.51f, .84f, .144f), new(.018f, 1.6f, .01f), Brass);
        Box(new(.38f, 1.67f, 0), new(.112f, .22f, .025f), Brass);
        // Поварской колпак на обложке.
        foreach (int i in new[] { -1, 1, 0 })
            Disc(.06f + i * .18f, .72f - .09f * Math.Abs(i), .151f, .172f, Paper);
        Box(new(.06f, .48f, .16f), new(.45f, .32f, .018f), Paper);
        Box(new(.06f, .4f, .177f), new(.46f, .024f, .01f), red);
        Box(new(.06f, 1.06f, .15f), new(.86f, .022f, .012f), Brass);
        // Р Е Ц Е П Т Ы
        int[][] letters =
        [
            [7,5,7,4,4], [7,4,7,4,7], [5,5,5,7,1], [7,4,7,4,7],
            [7,5,5,5,5], [7,2,2,2,2], [17,17,29,21,29]
        ];
        for (int i = 0; i < letters.Length; i++)
        for (int row = 0; row < 5; row++)
        for (int col = 0; col < (i == 6 ? 5 : 3); col++)
            if ((letters[i][row] & ((i == 6 ? 16 : 4) >> col)) != 0)
                Box(new(.06f + (4 * i + col - 14) * .036f, 1.43f - row * .045f, .15f),
                    new(.036f, .045f, .012f), Paper, 0);
    }

    private void Vertex(Vector3 p, Vector3 n, Vector3 c)
    {
        p = Vector3.Transform(p, _pose);
        n = Vector3.TransformNormal(n, _pose);
        _vertices.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, c.X, c.Y, c.Z]);
    }

    private void Disc(float x, float y, float z, float radius, Vector3 color)
    {
        Vector3 center = new(x, y, z);
        for (int i = 0; i < 40; i++)
        {
            Vertex(center, Vector3.UnitZ, color);
            for (int j = i; j <= i + 1; j++)
            {
                float a = j * MathF.Tau / 40;
                Vertex(center + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * radius, Vector3.UnitZ, color);
            }
        }
    }

    private void Box(Vector3 center, Vector3 size, Vector3 color, float radius = 0)
    {
        var half = size / 2;
        radius = Math.Min(radius, .9f * Math.Min(half.X, Math.Min(half.Y, half.Z)));
        var core = half - new Vector3(radius);
        Vector3[] axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        int steps = radius > 0 ? 5 : 1;
        for (int face = 0; face < 6; face++)
        {
            var n = axes[face % 3] * (face < 3 ? 1 : -1);
            var u = axes[(face + 1) % 3];
            var v = Vector3.Cross(n, u);
            float Coord(int i) => steps == 1 ? 2 * i - 1 : i switch { 0 => -1, 1 => -.5f, 4 => .5f, 5 => 1, _ => 0 };
            void Point(int x, int y)
            {
                var dir = n + u * Coord(x) + v * Coord(y);
                var normal = steps == 1 ? n : Vector3.Normalize(dir);
                Vertex(center + core * (n + u * (x * 2 < steps ? -1 : 1) + v * (y * 2 < steps ? -1 : 1))
                    + normal * radius, normal, color);
            }
            for (int i = 0; i < steps; i++)
            for (int j = 0; j < steps; j++)
            {
                Point(i,j); Point(i+1,j); Point(i+1,j+1);
                Point(i,j); Point(i+1,j+1); Point(i,j+1);
            }
        }
    }
}
