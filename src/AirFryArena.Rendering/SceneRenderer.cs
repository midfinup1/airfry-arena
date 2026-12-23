using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.ES20;

namespace AirFryArena.Rendering;

public enum KitchenObject { None, Player, Book, Fryer }

public sealed class SceneRenderer : IDisposable
{
    private int _program;
    private int _vao;
    private readonly List<int> _buffers = [];
    private readonly float[] _matrix = new float[16];
    private int _transform;
    private int _model;
    private int _tint;
    private int _eye;
    private int _surface;
    private int _variation;
    private int _backRow;
    private int _frontRow;
    private Matrix4x4 _camera;
    private readonly Dictionary<FoodKind, Mesh> _food = [];
    private Mesh _bone;
    private Mesh _ring;
    private Mesh _wall;
    private Mesh _table;
    private Mesh _kitchen;
    private Mesh _book;
    private Mesh _player;
    private Mesh _grip;
    private Mesh _steam;
    private float _steamTime;
    private float _heat;
    private bool _wasOpen;
    private Mesh _body;
    private Mesh _basket;
    private readonly Mesh[] _digits = new Mesh[10];
    private const float BasketTravel = 1.89f;
    private readonly Dictionary<Guid, float> _turns = [];
    private float _travel;
    private readonly System.Diagnostics.Stopwatch _clock = new();
    public bool IsMoving { get; private set; }
    private readonly record struct Mesh(int Buffer, int Count);

    private bool _preview;

    public void Initialize(bool es, bool preview = false)
    {
        if (!es) _vao = OpenTK.Graphics.OpenGL4.GL.GenVertexArray();
        string header = es ? "#version 100\nprecision highp float;\n" : "#version 150\n";
        string input = es ? "attribute" : "in";
        string output = es ? "varying" : "out";
        _program = GL.CreateProgram();
        Attach(ShaderType.VertexShader, header + $$"""
            {{input}} vec3 position;
            {{input}} vec3 normal;
            {{input}} vec3 color;
            uniform mat4 transform;
            uniform mat4 model;
            uniform vec3 tint;
            uniform vec3 eye;
            {{output}} vec3 shade;
            {{output}} vec3 localPoint;
            {{output}} vec3 reflection;
            uniform vec3 surface;
            void main() {
                vec3 n = normalize(mat3(model) * normal);
                float diffuse = max(dot(n, normalize(vec3(-0.5, 0.9, 0.6))), 0.0);
                float rim = max(dot(n, normalize(vec3(0.7, 0.5, -0.5))), 0.0);
                vec3 view = normalize(eye - (model * vec4(position, 1.0)).xyz);
                reflection = reflect(-view, n);
                vec3 halfway = normalize(view + normalize(vec3(-0.65, 0.85, 0.5)));
                float highlight = pow(max(dot(n, halfway), 0.0), 32.0);
                float edge = pow(1.0 - clamp(dot(view, n), 0.0, 1.0), 3.0);
                shade = color * tint * (0.49 + 0.59 * diffuse + 0.28 * rim)
                    + vec3(0.82, 0.91, 1.0) * (0.16 * highlight + 0.095 * edge);
                localPoint = position;
                if (surface.x > 0.0) {
                    shade = color * tint * (0.37 + 0.69 * diffuse + 0.17 * rim)
                        + vec3(1.0, 0.87, 0.65) * highlight * surface.z;
                }
                gl_Position = transform * vec4(position, 1.0);
                if (surface.x == -7.0) gl_Position.xy += surface.yz * gl_Position.w;
            }
            """);
        string varying = es ? "varying" : "in";
        string pixel = es ? "gl_FragColor" : "pixel";
        Attach(ShaderType.FragmentShader, header + $$"""
            {{varying}} vec3 shade;
            {{varying}} vec3 localPoint;
            {{varying}} vec3 reflection;
            {{(es ? "" : "out vec4 pixel;")}}
            uniform vec3 surface;
            uniform float variation;
            uniform vec3 backRow;
            uniform vec3 frontRow;

            float hash(vec3 p) {
                p = fract(p * vec3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return fract((p.x + p.y) * p.z);
            }

            float noise(vec3 p) {
                vec3 cell = floor(p);
                vec3 w = fract(p);
                w = w * w * (3.0 - 2.0 * w);
                vec3 dx = vec3(1,0,0), dy = vec3(0,1,0), dz = vec3(0,0,1);
                return mix(
                    mix(mix(hash(cell), hash(cell+dx), w.x), mix(hash(cell+dy), hash(cell+dy+dx), w.x), w.y),
                    mix(mix(hash(cell+dz), hash(cell+dz+dx), w.x), mix(hash(cell+dy+dz), hash(cell+dy+dz+dx), w.x), w.y),
                    w.z);
            }

            float contact(vec2 p, vec2 extent) {
                vec2 d = max(abs(p) - extent, 0.0);
                return exp(-8.0 * dot(d,d));
            }

            vec3 tiles(vec2 p) {
                vec2 uv = p / vec2(1.43, 0.59);
                uv.x += 0.5 * mod(floor(uv.y), 2.0);
                vec2 edge = (0.5 - abs(fract(uv) - 0.5)) * vec2(1.43, 0.59);
                float gap = min(edge.x, edge.y);
                float bevel = smoothstep(0.008, 0.032, gap);
                float shade = 0.9 + 0.15 * hash(vec3(floor(uv), 0.0));
                vec3 glaze = vec3(0.084, 0.207, 0.194) * shade;
                glaze += vec3(0.05) * (1.0 - bevel) * fract(uv.y);
                vec3 tile = mix(vec3(0.035, 0.082, 0.078), glaze, smoothstep(0.005, 0.018, gap));
                bool preview = surface.z > 0.5;
                vec2 shelf = preview ? vec2(2.15, 2.08) : vec2(2.53, 1.64);
                float shadow = contact(p - shelf, vec2(preview ? 0.77 : 0.94, 0.045));
                vec2 rack = (p - vec2(preview ? -5.37 : -6.04, 2.56)) / (preview ? 0.81 : 1.0);
                shadow = max(shadow, contact(rack, vec2(1.16, 0.01)) * 0.6);
                for (int i = -1; i <= 1; i++) {
                    vec2 tool = rack - vec2(0.03 + float(i) * 0.78, -1.13);
                    shadow = max(shadow, contact(tool * vec2(1.7, 1.0), vec2(0.07, 0.8)) * 0.55);
                }
                return tile * (1.0 - 0.55 * shadow) * (0.7 + 0.3 * smoothstep(0.0, 0.5, p.y));
            }

            vec3 wood(vec2 p) {
                float plank = floor(p.y * 1.4);
                float seam = abs(fract(p.y * 1.4) - 0.5);
                float warp = noise(vec3(p.x * 0.63, p.y * 3.0, plank));
                float grain = noise(vec3(p.x * 2.0, p.y * 96.0 + warp * 7.0, plank));
                float streak = sin(p.y * 90.0 + warp * 15.0);
                vec3 oak = vec3(0.64, 0.405, 0.255) * (0.84 + 0.14 * grain + 0.18 * warp
                    + 0.021 * streak + 0.11 * hash(vec3(plank)) - 0.19 * smoothstep(0.488, 0.5, seam));
                float shadow = contact(p, vec2(1.09, 1.09));
                bool menu = surface.z > 0.5;
                vec2 player = mat2(0.796, 0.605, -0.605, 0.796) * (p - (menu ? vec2(-1.32, 1.97) : vec2(-2.67, 1.26)));
                shadow = max(shadow, contact(player, menu ? vec2(0.55, 0.2) : vec2(0.76, 0.26)));
                shadow = max(shadow, contact(p - (menu ? vec2(2.06, -0.26) : vec2(2.57, -0.57)), vec2(0.53, 0.09)));
                shadow = max(shadow, contact(p - vec2(0.0, surface.y), vec2(0.85, 0.93)) * 0.58);
                shadow = max(shadow, contact(p - (menu ? vec2(-2.01, 0.79) : vec2(-4.96, 0.34)), vec2(0.23)));
                shadow = max(shadow, contact(p - (menu ? vec2(2.82, -0.26) : vec2(3.89, -0.93)), vec2(0.3, 0.06)));
                vec2 board = mat2(0.878, 0.479, -0.479, 0.878) * (p - (menu ? vec2(2.13, 0.93) : vec2(2.94, 0.38)));
                shadow = max(shadow, contact(board, vec2(0.68, 0.35)));
                return oak * (1.0 - 0.69 * shadow) * (0.68 + 0.32 * exp(-0.06 * dot(p,p)));
            }

            // Rising wisps above the hot basket.
            vec4 vapor(vec2 p) {
                float t = surface.y;
                float plume = 0.0;
                for (int i = -1; i <= 1; i++) {
                    float k = float(i);
                    float x = p.x - k * 0.53 - 0.13 * sin(7.0 * p.y + 3.0 * t + k * 4.0);
                    plume += exp(-x*x*33.0);
                }
                float cloud = noise(vec3(p * vec2(5.0, 3.0) + vec2(0.0, t * 1.8), t));
                float edge = 1.0 - smoothstep(0.48, 1.0, length(p));
                float alpha = edge * surface.z * (0.10 + plume * 0.43) * smoothstep(0.16, 0.8, cloud);
                return vec4(1.0, 0.95, 0.87, alpha);
            }

            vec3 appliance(vec3 base) {
                vec3 ray = normalize(reflection);
                float strip = exp(-32.0 * (ray.x + 0.52) * (ray.x + 0.52));
                float edge = smoothstep(0.74, 1.0, abs(ray.x));
                float metal = smoothstep(0.34, 0.45, base.b);
                vec3 highlight = vec3(0.67, 0.81, 1.0) * (0.13 * strip + 0.15 * edge);
                vec3 finish = base * vec3(0.79, 0.86, 1.03) * (0.74 + localPoint.y * 0.13);
                float brushed = hash(floor(localPoint * vec3(6.0, 420.0, 6.0))) - 0.5;
                finish += vec3(0.037 * brushed);
                finish += highlight * (1.0 + metal);
                if (surface.x == -2.0) {
                    if (localPoint.z > 1.37) return base * 1.35;
                    if (localPoint.z > 1.34 && localPoint.y > 2.34 && localPoint.y < 3.05) {
                        float gloss = smoothstep(0.1, 0.65, localPoint.x + localPoint.y - 2.7);
                        return vec3(0.026, 0.038, 0.065) + 0.055 * gloss + highlight * 0.28;
                    }
                    float trim = 1.0 - smoothstep(0.012, 0.025, abs(localPoint.y - 1.997));
                    finish = mix(finish, vec3(0.75, 0.46, 0.24) + highlight, trim);
                }
                return finish;
            }

            void main() {
                if (surface.x == -7.0) {
                    {{pixel}} = vec4(1.0, 0.9, 0.46, 1.0);
                    return;
                }
                vec3 result = shade;
                if (surface.x == -6.0) {
                    {{pixel}} = vapor(localPoint.xz);
                    return;
                }
                if (surface.x == -5.0) result = wood(localPoint.xz);
                if (surface.x == -3.0) result = tiles(vec2(localPoint.x, -localPoint.z));
                if (surface.x == -2.0 || surface.x == -1.0) result = appliance(shade);
                if (surface.x == -4.0) result = vec3(1.0, 0.69, 0.31);
                if (surface.x > 0.0) {
                    // Keep the grain attached to the mesh during a flip.
                    vec3 p = localPoint + vec3(variation, 0.0, -variation);
                    float grain = noise(p * 117.0);
                    float mottling = noise(p * 19.0);
                    float roast = smoothstep(0.42, 0.84, 0.55 * mottling + 0.45 * noise(p * 8.0));
                    result *= 0.82 + 0.22 * mottling + 0.2 * grain;
                    if (surface.x > 2.5) {
                        float buds = 1.0 - smoothstep(0.03, 0.14, localPoint.z);
                        result *= mix(1.04, 0.83 + 0.49 * grain, buds);
                    } else {
                        float spots = smoothstep(0.78, 0.96, noise(p * 65.0));
                        result *= 1.0 - spots * 0.46;
                        result *= mix(vec3(1), vec3(0.59, 0.31, 0.14), roast * surface.y);
                    }
                } else if (surface.x == -1.0 && localPoint.y < 0.5) {
                    vec3 x = (localPoint.x - vec3(-0.62, 0.0, 0.62)) / 0.31;
                    vec2 z = (localPoint.z - vec2(-0.34, 0.46)) / 0.41;
                    vec3 mask = backRow * exp(-z.x*z.x) + frontRow * exp(-z.y*z.y);
                    result *= 1.0 - 0.77 * dot(exp(-x*x), mask);
                }
                {{pixel}} = vec4(result, 1.0);
            }
            """);
        GL.BindAttribLocation(_program, 0, "position");
        GL.BindAttribLocation(_program, 1, "normal");
        GL.BindAttribLocation(_program, 2, "color");
        GL.LinkProgram(_program);
        GL.GetProgram(_program, GetProgramParameterName.LinkStatus, out int linked);
        if (linked == 0) throw new InvalidOperationException(GL.GetProgramInfoLog(_program));
        _transform = GL.GetUniformLocation(_program, "transform");
        _model = GL.GetUniformLocation(_program, "model");
        _eye = GL.GetUniformLocation(_program, "eye");
        _tint = GL.GetUniformLocation(_program, "tint");
        _variation = GL.GetUniformLocation(_program, "variation");
        _surface = GL.GetUniformLocation(_program, "surface");
        _backRow = GL.GetUniformLocation(_program, "backRow");
        _frontRow = GL.GetUniformLocation(_program, "frontRow");
        var model = AirFryerModel.Load();
        _wall = Upload(Plane(40, -30, 0));
        _table = Upload(Plane(40, Kitchen.WallZ, 18));
        _steam = Upload(Plane(1, -1, 1));
        _preview = preview;
        _kitchen = Upload(Kitchen.Furnish(preview));
        _book = Upload(Kitchen.BookMesh(preview));
        _player = Upload(Kitchen.PlayerMesh(preview));
        _grip = Upload(Kitchen.Grip());
        _body = Upload(model.Body);
        _basket = Upload(model.Basket);
        for (int i = 0; i < _digits.Length; i++)
            _digits[i] = Upload(AirFryerModel.Digit(i));
        foreach (FoodKind kind in Enum.GetValues<FoodKind>())
            _food.Add(kind, Upload(Ingredients.Create(kind)));
        _bone = Upload(Ingredients.Bone());
        _ring = Upload(Ingredients.Ring());
        _clock.Start();
    }

    private void Attach(ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        try
        {
            GL.ShaderSource(shader, source);
            GL.CompileShader(shader);
            GL.GetShader(shader, ShaderParameter.CompileStatus, out int compiled);
            if (compiled == 0) throw new InvalidOperationException(GL.GetShaderInfoLog(shader));
            GL.AttachShader(_program, shader);
        }
        finally { GL.DeleteShader(shader); }
    }

    private static float[] Plane(float width, float back, float front) =>
    [
        -width,0,back,  0,1,0, 1,1,1, -width,0,front, 0,1,0, 1,1,1, width,0,front, 0,1,0, 1,1,1,
        -width,0,back,  0,1,0, 1,1,1, width,0,front,  0,1,0, 1,1,1, width,0,back,  0,1,0, 1,1,1
    ];

    private Mesh Upload(float[] vertices)
    {
        int buffer = GL.GenBuffer();
        _buffers.Add(buffer);
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);
        return new Mesh(buffer, vertices.Length / 9);
    }

    public void Render(int framebuffer, int width, int height, bool open, int temperature,
        Portion?[] slots, int? selected, int? hover, KitchenObject highlight, float scale)
    {
        if (_vao != 0) OpenTK.Graphics.OpenGL4.GL.BindVertexArray(_vao);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
        GL.Viewport(0, 0, width, height);
        GL.Enable(EnableCap.DepthTest);
        GL.ClearColor(27f / 255, 25f / 255, 50f / 255, 1);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.UseProgram(_program);
        for (int i = 0; i < 3; i++) GL.EnableVertexAttribArray(i);
        float dt = Math.Min(.1f, (float)_clock.Elapsed.TotalSeconds);
        _clock.Restart();
        _travel = Math.Clamp(_travel + (open ? dt : -dt) / .48f, 0, 1);
        IsMoving = _travel != (open ? 1f : 0f);
        float eased = _travel * _travel * (3 - 2 * _travel);
        float slide = BasketTravel * eased;
        UpdateCamera((float)width / height, eased, _preview);
        var wall = Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 0, Kitchen.WallZ);
        Draw(_wall, wall, Vector3.One, new(-3, 0, _preview ? 1 : 0));
        Draw(_table, Matrix4x4.CreateTranslation(0, .019f, 0), Vector3.One, new(-5, slide, _preview ? 1 : 0));
        Draw(_kitchen, Matrix4x4.Identity, Vector3.One);
        var drawer = Matrix4x4.CreateTranslation(0, 0, slide);
        if (highlight == KitchenObject.Fryer && _travel == (open ? 1f : 0f))
            DrawOutline();
        Draw(_grip, drawer, Vector3.One);
        Draw(_body, Matrix4x4.Identity, Vector3.One, new(-2, 0, 0));
        DrawTemperature(temperature);
        float Occupied(int index) => slots[index].HasValue ? 1f : 0f;
        GL.Uniform3(_backRow, Occupied(0), Occupied(1), Occupied(2));
        GL.Uniform3(_frontRow, Occupied(3), Occupied(4), Occupied(5));
        Draw(_basket, drawer, Vector3.One, new(-1, 0, 0));
        DrawContents(slots, selected, hover, slide, dt);
        DrawSteam(open, temperature, slide, dt);

        // В меню книга и магнитофон находятся на переднем плане. Сохраняем цвет
        // кухни, но начинаем новый слой глубины для силуэтов и самих предметов.
        if (_preview) GL.Clear(ClearBufferMask.DepthBufferBit);
        if (highlight is KitchenObject.Player or KitchenObject.Book && _travel == 0)
            DrawOutline();
        Draw(_player, Matrix4x4.Identity, Vector3.One);
        Draw(_book, Matrix4x4.Identity, Vector3.One);
        for (int i = 0; i < 3; i++) GL.DisableVertexAttribArray(i);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        GL.UseProgram(0);
        GL.Disable(EnableCap.DepthTest);
        if (_vao != 0) OpenTK.Graphics.OpenGL4.GL.BindVertexArray(0);

        void DrawOutline()
        {
            // Рисуем силуэт со сдвигом на три экранные точки. Сама модель закроет середину.
            GL.DepthMask(false);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathF.PI / 4;
                var offset = new Vector3(-7, 6 * scale * MathF.Cos(angle) / width, 6 * scale * MathF.Sin(angle) / height);
                switch (highlight)
                {
                    case KitchenObject.Player: Draw(_player, Matrix4x4.Identity, Vector3.One, offset); break;
                    case KitchenObject.Book: Draw(_book, Matrix4x4.Identity, Vector3.One, offset); break;
                    case KitchenObject.Fryer:
                        if (!open) Draw(_body, Matrix4x4.Identity, Vector3.One, offset);
                        Draw(_basket, drawer, Vector3.One, offset);
                        Draw(_grip, drawer, Vector3.One, offset);
                        break;
                }
            }
            GL.DepthMask(true);
        }
    }

    private void DrawSteam(bool open, int temperature, float slide, float dt)
    {
        if (open && !_wasOpen)
        {
            _heat = Math.Clamp((temperature - 45) / 110f, 0, 1);
            _steamTime = 0;
        }
        _wasOpen = open;
        if (!open || _heat == 0 || _steamTime >= 2.3f) return;
        _steamTime += dt;
        IsMoving = true;
        float fade = Math.Clamp((2.3f - _steamTime) / 1.6f, 0, 1);
        float opacity = _heat * fade * Math.Clamp((slide - .55f) / 1.25f, 0, 1);
        if (opacity <= 0) return;
        var model = Matrix4x4.CreateTranslation(0, .88f + .38f * _steamTime, slide + .06f);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha);
        GL.DepthMask(false);
        Draw(_steam, model, Vector3.One, new(-6, _steamTime, opacity));
        GL.DepthMask(true);
        GL.Disable(EnableCap.Blend);
    }

    private void DrawTemperature(int temperature)
    {
        // Выравниваем число по правому краю, рядом со знаком °C.
        temperature = Math.Clamp(temperature, 0, 999);
        float x = .09f;
        do
        {
            Draw(_digits[temperature % 10], Matrix4x4.CreateTranslation(x, 2.79f, 1.38f),
                Vector3.One, new(-4, 0, 0));
            x -= .245f;
            temperature /= 10;
        } while (temperature > 0);
    }

    private void UpdateCamera(float aspect, float eased, bool preview)
    {
        var basketCenter = (SlotCenter(0, BasketTravel) + SlotCenter(5, BasketTravel)) / 2;
        var target = Vector3.Lerp(new(0, 1.65f, .25f), basketCenter, eased);
        var direction = Vector3.Normalize(Vector3.Lerp(new(.38f, .36f, 1), new(0, 3.2f, 1), eased));
        float distance = float.Lerp(Math.Max(8.35f, 14.7f / aspect), Math.Max(3.84f, 4.38f / aspect), eased);
        // Полка находится за грилем и ближе всего к правой границе кадра.
        // В высоком окне учитываем глубину стены при расчёте отступа.
        if (preview) distance = Math.Max(8.6f, 19.5f / aspect - 2.4f);
        var eye = target + direction * distance;
        GL.Uniform3(_eye, eye.X, eye.Y, eye.Z);
        var view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(.65f, aspect, .1f, 100);
        // В меню оставляем левую часть кадра для выбора режима.
        if (preview) projection.M31 = -.335f;
        _camera = view * projection;
    }

    private void DrawContents(Portion?[] slots, int? selected, int? hover, float slide, float dt)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var center = SlotCenter(i, slide);
            var ring = i == selected ? new Vector3(1.3f, .76f, .14f)
                : i == hover ? new Vector3(.35f, 1.15f, 1.2f) : new Vector3(.43f, .5f, .55f);
            Draw(_ring, Matrix4x4.CreateTranslation(center), ring);
            if (slots[i] is not { } item) continue;
            float goal = item.Flipped ? 1 : 0;
            float previous = _turns.GetValueOrDefault(item.Id, goal);
            float turn = previous + Math.Clamp(goal - previous, -dt * 3, dt * 3);
            _turns[item.Id] = turn;
            IsMoving |= turn != goal;
            float yaw = (item.Id.GetHashCode() & 255) / 255f * .32f - .16f;
            GL.Uniform1(_variation, yaw);
            float lift = item.Kind == FoodKind.Potato ? .08f : .141f;
            var model = Matrix4x4.CreateRotationZ(turn * MathF.PI) * Matrix4x4.CreateRotationY(yaw) *
                Matrix4x4.CreateTranslation(center + new Vector3(0, lift + .22f * MathF.Sin(turn * MathF.PI), 0));
            var browned = item.Kind == FoodKind.Broccoli ? new Vector3(1.12f, .95f, .64f) : new Vector3(1, .82f, .58f);
            var crust = Vector3.Lerp(Vector3.One, browned, Math.Clamp(item.Crust, 0, 1));
            var material = item.Kind switch
            {
                FoodKind.Chicken => new Vector3(1, item.Crust, .15f),
                FoodKind.Potato => new Vector3(2, item.Crust, .065f),
                _ => new Vector3(3, item.Crust, .03f)
            };
            Draw(_food[item.Kind], model, item.Color * crust, material);
            if (item.Kind == FoodKind.Chicken) Draw(_bone, model, new(.99f, .91f, .78f));
        }
        foreach (var id in _turns.Keys)
        {
            bool present = false;
            foreach (var slot in slots) present |= slot?.Id == id;
            if (!present) _turns.Remove(id);
        }
    }

    public Vector2? SlotPosition(int index)
    {
        if (_travel < 1) return null;
        var point = SlotCenter(index, BasketTravel) + new Vector3(0, .1f, 0);
        var clip = Vector4.Transform(new Vector4(point, 1), _camera);
        return new Vector2((1 + clip.X / clip.W) / 2, (1 - clip.Y / clip.W) / 2);
    }

    public KitchenObject HitTest(float x, float y, bool open)
    {
        if (_travel != (open ? 1f : 0f)) return KitchenObject.None;
        if (!open)
        {
            if (HitsBox(x, y, Kitchen.PlayerPose(_preview), new(-.84f, 0, -.33f), new(.84f, 1.31f, .4f)))
                return KitchenObject.Player;
            if (HitsBox(x, y, Kitchen.BookPose(_preview), new(-.70f, 0, -.14f), new(.67f, 1.7f, .18f)))
                return KitchenObject.Book;
        }
        return HitsFryer(x, y, open) ? KitchenObject.Fryer : KitchenObject.None;
    }

    private bool HitsFryer(float x, float y, bool open)
    {
        if (_preview) return false;
        if (!open)
            return _travel == 0 &&
                (HitsBox(x, y, Matrix4x4.Identity, new(-1.32f, .12f, -1.32f), new(1.32f, 3.38f, 1.34f)) ||
                 HitsBox(x, y, Matrix4x4.Identity, new(-.19f, .53f, 1.34f), new(.19f, 1.63f, 1.98f)));

        // Только передний край открытой корзины, за пределами всех шести мест.
        return _travel == 1 && Pick(x, y) == null &&
            HitsBox(x, y, Matrix4x4.Identity, new(-1.25f, .16f, BasketTravel + 1.04f),
                new(1.25f, 1.87f, BasketTravel + 1.41f));
    }

    private bool HitsBox(float x, float y, Matrix4x4 pose, Vector3 min, Vector3 max)
    {
        if (!Matrix4x4.Invert(pose * _camera, out var inverse)) return false;
        var start = Unproject(inverse, x, y, 0);
        var direction = Unproject(inverse, x, y, 1) - start;
        var a = (min - start) / direction;
        var b = (max - start) / direction;
        var near = Vector3.Min(a, b);
        var far = Vector3.Max(a, b);
        return Math.Max(0, Math.Max(near.X, Math.Max(near.Y, near.Z))) <= Math.Min(far.X, Math.Min(far.Y, far.Z));
    }

    private static Vector3 Unproject(Matrix4x4 inverse, float x, float y, float depth)
    {
        var point = Vector4.Transform(new Vector4(2 * x - 1, 1 - 2 * y, depth, 1), inverse);
        return new Vector3(point.X, point.Y, point.Z) / point.W;
    }

    // Преобразуем координаты указателя в луч через ближнюю и дальнюю плоскости камеры.
    public int? Pick(float x, float y)
    {
        if (_travel < 1 || !Matrix4x4.Invert(_camera, out var inverse)) return null;
        var origin = Unproject(inverse, x, y, 0);
        var ray = Unproject(inverse, x, y, 1) - origin;
        var hit = origin + ray * ((.58f - origin.Y) / ray.Y);
        for (int i = 0; i < 6; i++)
        {
            var delta = hit - SlotCenter(i, BasketTravel);
            if (Math.Abs(delta.X) <= .31f && Math.Abs(delta.Z) <= .4f) return i;
        }
        return null;
    }

    private static Vector3 SlotCenter(int i, float slide) =>
        new((i % 3 - 1) * .62f, .5f, slide + (i / 3 == 0 ? -.34f : .46f));

    private void Draw(Mesh mesh, Matrix4x4 model, Vector3 tint, Vector3 surface = default)
    {
        SetMatrix(_model, model);
        SetMatrix(_transform, model * _camera);
        GL.Uniform3(_surface, surface.X, surface.Y, surface.Z);
        GL.Uniform3(_tint, tint.X, tint.Y, tint.Z);
        GL.BindBuffer(BufferTarget.ArrayBuffer, mesh.Buffer);
        for (int i = 0; i < 3; i++)
            GL.VertexAttribPointer(i, 3, VertexAttribPointerType.Float, false, 36, i * 12);
        GL.DrawArrays(PrimitiveType.Triangles, 0, mesh.Count);
    }

    private void SetMatrix(int location, Matrix4x4 value)
    {
        MemoryMarshal.Write(MemoryMarshal.AsBytes(_matrix.AsSpan()), in value);
        GL.UniformMatrix4(location, 1, false, _matrix);
    }

    public void Dispose()
    {
        foreach (int buffer in _buffers) GL.DeleteBuffer(buffer);
        _buffers.Clear();
        if (_vao != 0) OpenTK.Graphics.OpenGL4.GL.DeleteVertexArray(_vao);
        GL.DeleteProgram(_program);
        _program = 0;
    }
}
