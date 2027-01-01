// Just enough of UnityEngine (math, transforms, mesh data) to run the presentation code outside Unity, so contact and
// falls can be looked at and measured on a machine without the editor. Same handedness and Euler order (Z, X, Y) as Unity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Epsilon = 1.4e-45f, Infinity = float.PositiveInfinity;
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Tan(float a) => (float)Math.Tan(a);
        public static float Acos(float a) => (float)Math.Acos(a);
        public static float Asin(float a) => (float)Math.Asin(a);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Exp(float a) => (float)Math.Exp(a);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Abs(float a) => Math.Abs(a);
        public static float Sign(float a) => a >= 0 ? 1 : -1;
        public static float Floor(float a) => (float)Math.Floor(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3 - 2 * t); return a + (b - a) * t; }
        public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0, l);
        public static float Round(float a) => (float)System.Math.Round(a); public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float t) => a + DeltaAngle(a, b) * Clamp01(t);
        public static float MoveTowards(float a, float b, float d) => Abs(b - a) <= d ? b : a + Sign(b - a) * d;
        public static float MoveTowardsAngle(float a, float b, float d) { float x = DeltaAngle(a, b); return Abs(x) <= d ? b : MoveTowards(a, a + x, d); }
        public static float PerlinNoise(float x, float y) => 0.5f + 0.5f * Sin(x * 1.7f + y * 3.1f);
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector2(x / m, y / m) : zero; } }
        public void Normalize() { this = normalized; }
        public static Vector2 zero => default;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator /(Vector2 a, float k) => new Vector2(a.x / k, a.y / k);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() { this = normalized; }
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) => Angle(a, b) * (Dot(axis, Cross(a, b)) < 0f ? -1f : 1f);
        public static Vector3 RotateTowards(Vector3 a, Vector3 b, float rad, float len) { float at = Angle(a, b) * Mathf.Deg2Rad; Vector3 ax = Cross(a, b); return at < 1e-5f || ax.sqrMagnitude < 1e-12f ? a : Quaternion.AngleAxis(Mathf.Min(rad, at) * Mathf.Rad2Deg, ax.normalized) * a; }
        public static float Angle(Vector3 a, Vector3 b) { float d = Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude); return d < 1e-15f ? 0 : Mathf.Acos(Mathf.Clamp(Dot(a, b) / d, -1, 1)) * Mathf.Rad2Deg; }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 ClampMagnitude(Vector3 v, float m) => v.sqrMagnitude > m * m ? v.normalized * m : v;
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { var v = b - a; float m = v.magnitude; return m <= d || m < 1e-9f ? b : a + v / m * d; }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - n * (Dot(v, n) / Mathf.Max(1e-12f, n.sqrMagnitude));
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => new Vector3(a.x / k, a.y / k, a.z / k);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override bool Equals(object o) => o is Vector3 v && v == this;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        public override string ToString() => $"({x:0.00}, {y:0.00}, {z:0.00})";
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2f;
            return v + t * q.w + Vector3.Cross(u, t);
        }
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static Quaternion AngleAxis(float deg, Vector3 axis) { axis = axis.normalized; float h = deg * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(h); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public Quaternion normalized { get { float m = Mathf.Sqrt(Dot(this, this)); return m < 1e-9f ? identity : new Quaternion(x / m, y / m, z / m, w / m); } }
        public static float Angle(Quaternion a, Quaternion b) => 2f * Mathf.Acos(Mathf.Min(1f, Mathf.Abs(Dot(a, b)))) * Mathf.Rad2Deg;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            t = Mathf.Clamp01(t); float d = Dot(a, b);
            if (d < 0) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); d = -d; }
            float ka, kb;
            if (d > 0.9995f) { ka = 1 - t; kb = t; }
            else { float o = Mathf.Acos(d), s = Mathf.Sin(o); ka = Mathf.Sin((1 - t) * o) / s; kb = Mathf.Sin(t * o) / s; }
            return new Quaternion(a.x * ka + b.x * kb, a.y * ka + b.y * kb, a.z * ka + b.z * kb, a.w * ka + b.w * kb).normalized;
        }
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float d) { float x = Angle(a, b); return x < 1e-4f ? b : Slerp(a, b, Mathf.Min(1f, d / x)); }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b);
            if (d < -0.99999f) { var ax = Vector3.Cross(Vector3.right, a); if (ax.sqrMagnitude < 1e-6f) ax = Vector3.Cross(Vector3.up, a); return AngleAxis(180, ax); }
            var c = Vector3.Cross(a, b); return new Quaternion(c.x, c.y, c.z, 1 + d).normalized;
        }
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized; if (f.sqrMagnitude < 1e-9f) return identity;
            var r = Vector3.Cross(up, f); if (r.sqrMagnitude < 1e-9f) return FromToRotation(Vector3.forward, f);
            r = r.normalized; var u = Vector3.Cross(f, r);
            float m00 = r.x, m10 = r.y, m20 = r.z, m01 = u.x, m11 = u.y, m21 = u.z, m02 = f.x, m12 = f.y, m22 = f.z, t = m00 + m11 + m22;
            Quaternion q;
            if (t > 0) { float s = Mathf.Sqrt(t + 1) * 2; q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s / 4); }
            else if (m00 > m11 && m00 > m22) { float s = Mathf.Sqrt(1 + m00 - m11 - m22) * 2; q = new Quaternion(s / 4, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            else if (m11 > m22) { float s = Mathf.Sqrt(1 + m11 - m00 - m22) * 2; q = new Quaternion((m01 + m10) / s, s / 4, (m12 + m21) / s, (m02 - m20) / s); }
            else { float s = Mathf.Sqrt(1 + m22 - m00 - m11) * 2; q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, s / 4, (m10 - m01) / s); }
            return q.normalized;
        }
        public Vector3 eulerAngles { get { var f = this * Vector3.forward; return new Vector3(-Mathf.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 0); } }
    }

    public struct Matrix4x4 { public Vector3 T; public static Matrix4x4 Translate(Vector3 v) => new Matrix4x4 { T = v }; }
    public struct Bounds { public Bounds(Vector3 c, Vector3 s) { } }
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }
    public enum SkinQuality { Bone1, Bone4 }
    public enum TextureFormat { RGBA32 }

    public class Object { public string name; public static void Destroy(object o) { } public static void DestroyImmediate(object o) { } public static implicit operator bool(Object o) => o != null; }
    public class Shader : Object { public bool isSupported; public static int PropertyToID(string n) => n.GetHashCode(); }
    public class MaterialPropertyBlock { public void Clear() { } public void SetTexture(int i, Texture2D t) { } public void SetFloat(int i, float f) { } }
    public class Material : Object { public Material() { } public Material(Shader s) { } public void SetTexture(int i, Texture2D t) { } public void SetFloat(int i, float f) { } public void SetVector(int i, Vector4 v) { } }
    public struct Vector4 { public float x, y, z, w; public Vector4(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } }
    public struct Color { public float r, g, b, a; public Color linear => this; public static implicit operator Color(Color32 c) => new Color { r = c.r / 255f, g = c.g / 255f, b = c.b / 255f, a = c.a / 255f }; }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public enum TextureWrapMode { Clamp }
    public static class Application { public static bool isPlaying => true; }
    public class Texture2D : Object { public Texture2D(int a, int b, TextureFormat f, bool m, bool l) { } public int width, anisoLevel; public TextureWrapMode wrapMode; public Color32[] GetPixels32() => new Color32[0]; public byte[] Png; public void LoadImage(byte[] b, bool r) { Png = b; } }
    public class TextAsset : Object { public byte[] bytes; }
    public static class Resources
    {
        public static string Dir;
        public static T Load<T>(string p) where T : class { var f = Path.Combine(Dir, p + ".bytes"); return File.Exists(f) ? new TextAsset { bytes = File.ReadAllBytes(f) } as T : null; }
    }
    public class Mesh : Object
    {
        public Rendering.IndexFormat indexFormat; public Vector3[] vertices, normals; public Vector2[] uv; public BoneWeight[] boneWeights; public int[] triangles; public Matrix4x4[] bindposes;
        public int vertexCount => vertices.Length; public readonly List<(string Name, Vector3[] Move)> Shapes = new List<(string, Vector3[])>();
        public void AddBlendShapeFrame(string n, float w, Vector3[] v, Vector3[] nrm, Vector3[] t) { Shapes.Add((n, v)); }
        public void RecalculateTangents() { } public void RecalculateNormals() { } public void RecalculateBounds() { } public void UploadMeshData(bool b) { }
    }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    }
    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }
    public class SkinnedMeshRenderer : Component { public Rendering.ShadowCastingMode shadowCastingMode; public void SetBlendShapeWeight(int i, float w) { } public void SetPropertyBlock(MaterialPropertyBlock b) { } public Mesh sharedMesh; public Transform[] bones; public Transform rootBone; public Material sharedMaterial; public bool updateWhenOffscreen, receiveShadows; public Bounds localBounds; public SkinQuality quality; }
    public class GameObject : Object
    {
        public Transform transform; public bool activeSelf = true; readonly List<object> _c = new List<object>();
        public GameObject(string n) { name = n; transform = new Transform { gameObject = this, name = n }; }
        public void SetActive(bool b) { activeSelf = b; }
        public T AddComponent<T>() where T : Component, new() { var c = new T { gameObject = this }; _c.Add(c); if (c is SkinnedMeshRenderer s && transform.parent != null) SkinExt.Register(transform.parent.gameObject, s); return c; }
        
        public T GetComponent<T>() where T : class => _c.OfType<T>().FirstOrDefault();
    }
    public class Transform : Component
    {
        public Transform parent; public Vector3 localPosition; public Quaternion localRotation = Quaternion.identity;
        public void SetParent(Transform p, bool keep) { parent = p; }
        public new Transform transform => this;
        public Quaternion rotation { get => parent == null ? localRotation : parent.rotation * localRotation; set => localRotation = (parent == null ? value : Quaternion.Inverse(parent.rotation) * value).normalized; }
        public Vector3 position { get => parent == null ? localPosition : parent.TransformPoint(localPosition); set => localPosition = parent == null ? value : parent.InverseTransformPoint(value); }
        public Vector3 eulerAngles => rotation.eulerAngles;
        public Vector3 forward => rotation * Vector3.forward;
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up => rotation * Vector3.up;
        public Vector3 TransformPoint(Vector3 p) => position + rotation * p;
        public Vector3 InverseTransformPoint(Vector3 p) => Quaternion.Inverse(rotation) * (p - position);
        public Vector3 TransformDirection(Vector3 v) => rotation * v;
        public Vector3 InverseTransformDirection(Vector3 v) => Quaternion.Inverse(rotation) * v;
    }
    public static class Time { static readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew(); public static double realtimeSinceStartupAsDouble => _sw.Elapsed.TotalSeconds; public static float deltaTime = 1f / 60f, time, unscaledDeltaTime = 1f / 60f; }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogWarning(object o) => Console.WriteLine(o); }
}
namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off, On } public enum IndexFormat { UInt16, UInt32 } }

namespace FootballGame.Game
{
    /// <summary>The preview keeps no gameplay log.</summary>
    static class GameplayLog { public static void Note(string what, params UnityEngine.Transform[] who) { } }
}
