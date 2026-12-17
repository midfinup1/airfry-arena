using System.Numerics;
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
    private Matrix4x4 _camera;
    private Mesh _cube;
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
            {{output}} vec3 shade;
            void main() {
                vec3 n = normalize(mat3(model) * normal);
                float diffuse = max(dot(n, normalize(vec3(-0.5, 0.9, 0.6))), 0.0);
                float rim = max(dot(n, normalize(vec3(0.7, 0.5, -0.5))), 0.0);
                shade = color * tint * (0.53 + 0.57 * diffuse + 0.26 * rim);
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
        _tint = GL.GetUniformLocation(_program, "tint");
        var data = new List<float>();
        foreach (var n in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            var a = new Vector3(n.Z, n.X, n.Y);
            var b = Vector3.Cross(n, a);
            foreach (var face in new[] { n, -n })
            foreach (var v in new[] { a+b, a-b, -a-b, -a-b, -a+b, a+b })
            {
                var point = face + v;
                data.AddRange([point.X, point.Y, point.Z, face.X, face.Y, face.Z, 1, .62f, .22f]);
            }
        }
        _cube = Upload(data.ToArray());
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

    public void Render(int framebuffer, int width, int height)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
        GL.Viewport(0, 0, width, height);
        GL.Enable(EnableCap.DepthTest);
        GL.ClearColor(.078f, .125f, .165f, 1);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        GL.UseProgram(_program);
        for (int i = 0; i < 3; i++) GL.EnableVertexAttribArray(i);
        float aspect = (float)width / height;
        var view = Matrix4x4.CreateLookAt(new Vector3(3, 3, 5) / Math.Min(1, aspect), Vector3.Zero, Vector3.UnitY);
        _camera = view * Matrix4x4.CreatePerspectiveFieldOfView(.65f, aspect, .1f, 100);
        Draw(_cube, Matrix4x4.Identity, Vector3.One);
        for (int i = 0; i < 3; i++) GL.DisableVertexAttribArray(i);
        GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        GL.UseProgram(0);
        GL.Disable(EnableCap.DepthTest);
    }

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
        System.Runtime.InteropServices.MemoryMarshal.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(_matrix.AsSpan()), in value);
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
