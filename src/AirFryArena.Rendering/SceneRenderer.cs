using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.ES20;

namespace AirFryArena.Rendering;

public sealed class SceneRenderer : IDisposable
{
    private int _program;
    private readonly List<int> _buffers = [];
    private readonly float[] _matrix = new float[16];
    private int _transform;
    private int _model;
    private int _tint;
    private int _eye;
    private Matrix4x4 _camera;
    private readonly Dictionary<FoodKind, Mesh> _food = [];
    private Mesh _bone;
    private Mesh _ring;
    private Mesh _body;
    private Mesh _basket;
    private const float BasketTravel = 1.89f;
    private readonly Dictionary<Guid, float> _turns = [];
    private float _travel;
    private readonly System.Diagnostics.Stopwatch _clock = new();
    public bool IsMoving { get; private set; }
    private readonly record struct Mesh(int Buffer, int Count);

    public void Initialize(bool es)
    {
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
            void main() {
                vec3 n = normalize(mat3(model) * normal);
                float diffuse = max(dot(n, normalize(vec3(-0.5, 0.9, 0.6))), 0.0);
                float rim = max(dot(n, normalize(vec3(0.7, 0.5, -0.5))), 0.0);
                vec3 view = normalize(eye - (model * vec4(position, 1.0)).xyz);
                vec3 halfway = normalize(view + normalize(vec3(-0.65, 0.85, 0.5)));
                float highlight = pow(max(dot(n, halfway), 0.0), 32.0);
                float edge = pow(1.0 - clamp(dot(view, n), 0.0, 1.0), 3.0);
                shade = color * tint * (0.49 + 0.59 * diffuse + 0.28 * rim)
                    + vec3(0.82, 0.91, 1.0) * (0.16 * highlight + 0.095 * edge);
                gl_Position = transform * vec4(position, 1.0);
            }
            """);
        Attach(ShaderType.FragmentShader, header + (es
            ? "varying vec3 shade; void main(){ gl_FragColor = vec4(shade, 1.0); }"
            : "in vec3 shade; out vec4 pixel; void main(){ pixel = vec4(shade, 1.0); }"));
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
        var model = AirFryerModel.Load();
        _body = Upload(model.Body);
        _basket = Upload(model.Basket);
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

    private Mesh Upload(float[] vertices)
    {
        int buffer = GL.GenBuffer();
        _buffers.Add(buffer);
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);
        return new Mesh(buffer, vertices.Length / 9);
    }

    public void Render(int framebuffer, int width, int height, bool open, Portion?[] slots, int? selected, int? hover)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
        GL.Viewport(0, 0, width, height);
        GL.Enable(EnableCap.DepthTest);
        GL.ClearColor(.078f, .125f, .165f, 1);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.UseProgram(_program);
        for (int i = 0; i < 3; i++) GL.EnableVertexAttribArray(i);
        float dt = Math.Min(.1f, (float)_clock.Elapsed.TotalSeconds);
        _clock.Restart();
        _travel = Math.Clamp(_travel + (open ? dt : -dt) / .48f, 0, 1);
        IsMoving = _travel != (open ? 1f : 0f);
        float eased = _travel * _travel * (3 - 2 * _travel);
        float slide = BasketTravel * eased;
        UpdateCamera((float)width / height, eased);
        Draw(_body, Matrix4x4.Identity, Vector3.One);
        Draw(_basket, Matrix4x4.CreateTranslation(0, 0, slide), Vector3.One);
        DrawContents(slots, selected, hover, slide, dt);
        for (int i = 0; i < 3; i++) GL.DisableVertexAttribArray(i);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        GL.UseProgram(0);
        GL.Disable(EnableCap.DepthTest);
    }

    private void UpdateCamera(float aspect, float eased)
    {
        var basketCenter = (SlotCenter(0, BasketTravel) + SlotCenter(5, BasketTravel)) / 2;
        var target = Vector3.Lerp(new(0, 1.65f, .25f), basketCenter, eased);
        var direction = Vector3.Normalize(Vector3.Lerp(new(.38f, .36f, 1), new(0, 3.2f, 1), eased));
        float distance = float.Lerp(7.65f, 3.35f, eased) / Math.Min(1, aspect);
        var eye = target + direction * distance;
        GL.Uniform3(_eye, eye.X, eye.Y, eye.Z);
        var view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY);
        _camera = view * Matrix4x4.CreatePerspectiveFieldOfView(.65f, aspect, .1f, 100);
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
            var model = Matrix4x4.CreateRotationZ(turn * MathF.PI) *
                Matrix4x4.CreateTranslation(center + new Vector3(0, .16f + .15f * MathF.Sin(turn * MathF.PI), 0));
            var crust = Vector3.Lerp(Vector3.One, new(1, .77f, .54f), Math.Clamp(item.Crust, 0, 1));
            Draw(_food[item.Kind], model, item.Color * crust);
            if (item.Kind == FoodKind.Chicken) Draw(_bone, model, new(.99f, .91f, .78f));
        }
        foreach (var id in _turns.Keys)
        {
            bool present = false;
            foreach (var slot in slots) present |= slot?.Id == id;
            if (!present) _turns.Remove(id);
        }
    }

    // Преобразуем координаты указателя в луч через ближнюю и дальнюю плоскости камеры.
    public int? Pick(float x, float y)
    {
        if (_travel < 1 || !Matrix4x4.Invert(_camera, out var inverse)) return null;
        Vector3 Unproject(float depth)
        {
            var point = Vector4.Transform(new Vector4(2 * x - 1, 1 - 2 * y, depth, 1), inverse);
            return new Vector3(point.X, point.Y, point.Z) / point.W;
        }

        var origin = Unproject(0);
        var ray = Unproject(1) - origin;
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

    private void Draw(Mesh mesh, Matrix4x4 model, Vector3 tint)
    {
        SetMatrix(_model, model);
        SetMatrix(_transform, model * _camera);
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
        GL.DeleteProgram(_program);
        _program = 0;
    }
}
