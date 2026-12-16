using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    // ---------------------------------------------------------------- attributes
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Class)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)] public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)] public class MinAttribute : Attribute { public MinAttribute(float f) { } }
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)] public class TextAreaAttribute : Attribute { public TextAreaAttribute() { } public TextAreaAttribute(int a, int b) { } }
    [AttributeUsage(AttributeTargets.Field)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)] public class RequireComponent : Attribute { public RequireComponent(Type t) { } }
    [AttributeUsage(AttributeTargets.Class)] public class CreateAssetMenuAttribute : Attribute { public string menuName; public string fileName; public int order; }
    [AttributeUsage(AttributeTargets.Class)] public class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.Class)] public class AddComponentMenu : Attribute { public AddComponentMenu(string s) { } }
    [AttributeUsage(AttributeTargets.Class)] public class ExecuteAlways : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public class ContextMenu : Attribute { public ContextMenu(string s) { } }
    [AttributeUsage(AttributeTargets.Method)] public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute() { } public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    [AttributeUsage(AttributeTargets.Field)] public class SpaceAttribute : Attribute { public SpaceAttribute() { } public SpaceAttribute(float f) { } }

    // ---------------------------------------------------------------- math
    public static class Mathf
    {
        public const float PI = 3.14159274F;
        public const float Infinity = float.PositiveInfinity;
        public const float NegativeInfinity = float.NegativeInfinity;
        public const float Deg2Rad = 0.0174532924F;
        public const float Rad2Deg = 57.29578F;
        public const float Epsilon = 1.401298E-45f;
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Tan(float f) => (float)Math.Tan(f);
        public static float Asin(float f) => (float)Math.Asin(f);
        public static float Acos(float f) => (float)Math.Acos(f);
        public static float Atan(float f) => (float)Math.Atan(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float f) => (float)Math.Sqrt(f);
        public static float Abs(float f) => Math.Abs(f);
        public static int Abs(int f) => Math.Abs(f);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Min(params float[] v) => 0;
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Min(params int[] v) => 0;
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Max(params float[] v) => 0;
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Max(params int[] v) => 0;
        public static float Pow(float f, float p) => (float)Math.Pow(f, p);
        public static float Exp(float p) => (float)Math.Exp(p);
        public static float Log(float f) => (float)Math.Log(f);
        public static float Log(float f, float p) => (float)Math.Log(f, p);
        public static float Log10(float f) => (float)Math.Log10(f);
        public static float Ceil(float f) => (float)Math.Ceiling(f);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Round(float f) => (float)Math.Round(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static float Sign(float f) => f >= 0 ? 1 : -1;
        public static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
        public static int Clamp(int v, int a, int b) => v < a ? a : (v > b ? b : v);
        public static float Clamp01(float v) => v < 0 ? 0 : (v > 1 ? 1 : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float LerpAngle(float a, float b, float t) { float d = Repeat(b - a, 360f); if (d > 180f) d -= 360f; return a + d * Clamp01(t); }
        public static float MoveTowards(float c, float t, float d) { if (Abs(t - c) <= d) return t; return c + Sign(t - c) * d; }
        public static float MoveTowardsAngle(float c, float t, float d) => MoveTowards(c, t, d);
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = -2f * t * t * t + 3f * t * t; return b * t + a * (1f - t); }
        public static float Gamma(float v, float a, float b) => v;
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-6f;
        public static float SmoothDamp(float c, float t, ref float v, float s) => t;
        public static float SmoothDamp(float c, float t, ref float v, float s, float max) => t;
        public static float SmoothDamp(float c, float t, ref float v, float s, float max, float dt) => t;
        public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0f, l);
        public static float PingPong(float t, float l) { t = Repeat(t, l * 2f); return l - Abs(t - l); }
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0f;
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); if (d > 180f) d -= 360f; return d; }
        public static int NextPowerOfTwo(int v) => v;
        public static float PerlinNoise(float x, float y) => 0;
    }

    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
        public static Vector2 up => new Vector2(0, 1);
        public static Vector2 down => new Vector2(0, -1);
        public static Vector2 left => new Vector2(-1, 0);
        public static Vector2 right => new Vector2(1, 0);
        public float magnitude => Mathf.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector2(x / m, y / m) : new Vector2(0, 0); } }
        public float this[int i] { get { return i == 0 ? x : y; } set { if (i == 0) x = value; else y = value; } }
        public void Normalize() { var n = normalized; x = n.x; y = n.y; }
        public void Set(float a, float b) { x = a; y = b; }
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
        public static Vector2 operator /(Vector2 a, Vector2 b) => new Vector2(a.x / b.x, a.y / b.y);
        public static bool operator ==(Vector2 a, Vector2 b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
        public bool Equals(Vector2 o) => this == o;
        public override bool Equals(object o) => o is Vector2 v && this == v;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode();
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
        public static Vector2 LerpUnclamped(Vector2 a, Vector2 b, float t) => new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);
        public static Vector2 MoveTowards(Vector2 a, Vector2 b, float d) { var v = b - a; float m = v.magnitude; if (m <= d || m == 0f) return b; return a + v / m * d; }
        public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public void Scale(Vector2 b) { x *= b.x; y *= b.y; }
        public static Vector2 Perpendicular(Vector2 a) => new Vector2(-a.y, a.x);
        public static Vector2 Reflect(Vector2 a, Vector2 n) { float f = -2f * Dot(n, a); return new Vector2(f * n.x + a.x, f * n.y + a.y); }
        public static float Angle(Vector2 a, Vector2 b) { float d = Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude); if (d < 1e-15f) return 0; return Mathf.Acos(Mathf.Clamp(Dot(a, b) / d, -1f, 1f)) * 57.29578f; }
        public static float SignedAngle(Vector2 a, Vector2 b) { float u = Angle(a, b); float s = Mathf.Sign(a.x * b.y - a.y * b.x); return u * s; }
        public static Vector2 ClampMagnitude(Vector2 v, float m) { if (v.sqrMagnitude > m * m) return v.normalized * m; return v; }
        public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y));
        public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        public static Vector2 SmoothDamp(Vector2 c, Vector2 t, ref Vector2 v, float s) => c;
        public override string ToString() => "";
        public string ToString(string f) => "";
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public float magnitude => Mathf.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector3(x / m, y / m, z / m) : new Vector3(0, 0, 0); } }
        public float this[int i] { get { return i == 0 ? x : (i == 1 ? y : z); } set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public void Normalize() { var n = normalized; x = n.x; y = n.y; z = n.z; }
        public void Set(float a, float b, float c) { x = a; y = b; z = c; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
        public static bool operator ==(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public bool Equals(Vector3 o) => this == o;
        public override bool Equals(object o) => o is Vector3 v && this == v;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { var v = b - a; float m = v.magnitude; if (m <= d || m == 0f) return b; return a + v / m * d; }
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static float Angle(Vector3 a, Vector3 b) => 0;
        public static Vector3 ClampMagnitude(Vector3 v, float m) { if (v.sqrMagnitude > m * m) return v.normalized * m; return v; }
        public static Vector3 Project(Vector3 a, Vector3 b) => a;
        public static Vector3 SmoothDamp(Vector3 c, Vector3 t, ref Vector3 v, float s) => c;
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => a;
        public override string ToString() => "";
    }

    public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } }
    public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }
    public struct Vector3Int { public int x, y, z; public Vector3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; } }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        // 2D only: rotation about z by `deg` degrees
        public Vector3 eulerAngles { get { float a = 2f * Mathf.Atan2(z, w) * Mathf.Rad2Deg; return new Vector3(0, 0, Mathf.Repeat(a, 360f)); } set { } }
        public static Quaternion Euler(float x, float y, float z) { float h = z * Mathf.Deg2Rad * 0.5f; return new Quaternion(0, 0, Mathf.Sin(h), Mathf.Cos(h)); }
        public static Quaternion Euler(Vector3 v) => Euler(v.x, v.y, v.z);
        public static Quaternion AngleAxis(float a, Vector3 axis) { float h = a * Mathf.Deg2Rad * 0.5f; return new Quaternion(0, 0, Mathf.Sin(h) * axis.z, Mathf.Cos(h)); }
        public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => a;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => a;
        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float d) => a;
        public static Quaternion LookRotation(Vector3 f) => identity;
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static float Angle(Quaternion a, Quaternion b) => 0;
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion a, Vector3 b)
        {
            // rotate about z (2D)
            float ang = 2f * Mathf.Atan2(a.z, a.w);
            float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
            return new Vector3(b.x * c - b.y * s, b.x * s + b.y * c, b.z);
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1; }
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
        public static Color red => new Color(1, 0, 0, 1);
        public static Color green => new Color(0, 1, 0, 1);
        public static Color blue => new Color(0, 0, 1, 1);
        public static Color yellow => new Color(1, 0.92f, 0.016f, 1);
        public static Color cyan => new Color(0, 1, 1, 1);
        public static Color magenta => new Color(1, 0, 1, 1);
        public static Color grey => new Color(.5f, .5f, .5f, 1);
        public static Color gray => new Color(.5f, .5f, .5f, 1);
        public static Color clear => new Color(0, 0, 0, 0);
        public float grayscale => 0;
        public float this[int i] { get { return i == 0 ? r : (i == 1 ? g : (i == 2 ? b : a)); } set { } }
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public static Color LerpUnclamped(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        public static Color operator *(Color a, float d) => new Color(a.r * d, a.g * d, a.b * d, a.a * d);
        public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color operator -(Color a, Color b) => new Color(a.r - b.r, a.g - b.g, a.b - b.b, a.a - b.a);
        public static bool operator ==(Color a, Color b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        public static bool operator !=(Color a, Color b) => !(a == b);
        public override bool Equals(object o) => o is Color c && this == c;
        public override int GetHashCode() => r.GetHashCode() ^ g.GetHashCode() ^ b.GetHashCode() ^ a.GetHashCode();
        public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a);
        public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
        public static void RGBToHSV(Color c, out float h, out float s, out float v) { h = s = v = 0; }
        public static Color HSVToRGB(float h, float s, float v) => white;
        public static Color HSVToRGB(float h, float s, float v, bool hdr) => white;
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color32(Color c) => new Color32(0, 0, 0, 0);
        public static Color32 Lerp(Color32 a, Color32 b, float t) => a;
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
        public Rect(Vector2 p, Vector2 s) { x = p.x; y = p.y; width = s.x; height = s.y; }
        public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height;
        public Vector2 center => new Vector2(x + width / 2, y + height / 2);
        public Vector2 size => new Vector2(width, height);
        public Vector2 position => new Vector2(x, y);
        public bool Contains(Vector2 p) => true;
        public bool Overlaps(Rect r) => true;
    }

    public struct Bounds
    {
        public Vector3 center { get; set; }
        public Vector3 size { get; set; }
        public Vector3 extents => size * 0.5f;
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
        public Bounds(Vector3 c, Vector3 s) { center = c; size = s; }
        public bool Contains(Vector3 p) => true;
        public bool Intersects(Bounds b) => true;
        public void Encapsulate(Vector3 p) { }
        public void Encapsulate(Bounds b) { }
        public void Expand(float a) { }
    }

    public struct LayerMask { public int value; public static implicit operator int(LayerMask m) => m.value; public static implicit operator LayerMask(int i) { LayerMask m; m.value = i; return m; } public static int NameToLayer(string s) => 0; public static int GetMask(params string[] s) => 0; }

    // ---------------------------------------------------------------- objects
    public class Object
    {
        internal bool destroyed;
        public string name { get; set; }
        // Like Unity: Destroy takes effect at the end of the frame (before rendering).
        internal static List<Object> pending = new List<Object>();
        public static void Destroy(Object o) { if ((object)o != null && !o.destroyed) pending.Add(o); }
        public static void Destroy(Object o, float t) { if ((object)o != null && !o.destroyed) pending.Add(o); }
        public static void DestroyImmediate(Object o) { if ((object)o != null) Kill(o); }
        public static void FlushDestroyed() { var l = new List<Object>(pending); pending.Clear(); foreach (var o in l) Kill(o); }
        private static void Kill(Object o)
        {
            if (o.destroyed) return;
            o.destroyed = true;
            var g = o as GameObject;
            // (object): the == operator above already counts the object just marked as null
            if ((object)g != null) { foreach (var c in g.components) c.destroyed = true; foreach (var ch in g.transform.children) Kill(ch.gameObject); }
        }
        public static void DontDestroyOnLoad(Object o) { }
        public static T Instantiate<T>(T o) where T : Object => o;
        public static T Instantiate<T>(T o, Transform parent) where T : Object => o;
        public static T Instantiate<T>(T o, Vector3 p, Quaternion r) where T : Object => o;
        public static T Instantiate<T>(T o, Vector3 p, Quaternion r, Transform parent) where T : Object => o;
        public static Object Instantiate(Object o) => o;
        public static Object Instantiate(Object o, Vector3 p, Quaternion r) => o;
        public static T FindObjectOfType<T>() where T : Object => null;
        public static T FindFirstObjectByType<T>() where T : Object => null;
        public static T FindAnyObjectByType<T>() where T : Object => null;
        public static T[] FindObjectsOfType<T>() where T : Object => new T[0];
        public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object => null;
        public static T[] FindObjectsByType<T>(FindObjectsInactive i, FindObjectsSortMode m) where T : Object => null;
        public static Object[] FindObjectsOfType(Type t) => null;
        public static implicit operator bool(Object o) => !((object)o == null || o.destroyed);
        private static bool IsNull(Object a) => (object)a == null || a.destroyed;
        public static bool operator ==(Object a, Object b)
        {
            bool an = IsNull(a), bn = IsNull(b);
            if (an || bn) return an && bn;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => base.Equals(o);
        public override int GetHashCode() => base.GetHashCode();
        public int GetInstanceID() => 0;
        public HideFlags hideFlags { get; set; }
        public override string ToString() => name;
    }
    public enum FindObjectsSortMode { None, InstanceID }
    public enum FindObjectsInactive { Exclude, Include }
    [Flags] public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }

    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject => null; }

    public class Component : Object
    {
        public Transform transform { get; internal set; }
        public GameObject gameObject { get; internal set; }
        public string tag { get; set; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public Component GetComponent(Type t) => null;
        public bool TryGetComponent<T>(out T c) { c = gameObject.GetComponent<T>(); return c != null; }
        public T GetComponentInChildren<T>() => gameObject.GetComponentInChildren<T>();
        public T GetComponentInChildren<T>(bool includeInactive) => gameObject.GetComponentInChildren<T>();
        public T GetComponentInParent<T>() => default(T);
        public T[] GetComponents<T>() => gameObject.GetComponents<T>();
        public T[] GetComponentsInChildren<T>() => gameObject.GetComponentsInChildren<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) => gameObject.GetComponentsInChildren<T>();
        public T[] GetComponentsInParent<T>() => null;
        public bool CompareTag(string t) => true;
        public void SendMessage(string m) { }
        public void SendMessage(string m, object o) { }
        public void BroadcastMessage(string m) { }
    }

    public class Behaviour : Component { public bool enabled { get; set; } = true; public bool isActiveAndEnabled => true; }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator r) { var c = new Coroutine(); c.it = r; c.owner = this; Scheduler.list.Add(c); Scheduler.Advance(c); return c; }
        public Coroutine StartCoroutine(string r) => null;
        public void StopCoroutine(Coroutine c) { if (c != null) c.done = true; }
        public void StopCoroutine(IEnumerator c) { }
        public void StopCoroutine(string c) { }
        public void StopAllCoroutines() { foreach (var c in Scheduler.list) if (c.owner == this) c.done = true; }
        public void Invoke(string m, float t) { }
        public void InvokeRepeating(string m, float t, float r) { }
        public void CancelInvoke() { }
        public void CancelInvoke(string m) { }
        public bool IsInvoking(string m) => false;
        public static void print(object o) { }
    }

    public class Coroutine : YieldInstruction { internal IEnumerator it; internal bool done; internal Coroutine child; internal float waitUntil = -1; internal MonoBehaviour owner; }
    public static class Scheduler
    {
        public static List<Coroutine> list = new List<Coroutine>();
        public static int exceptions = 0;
        internal static void Advance(Coroutine c)
        {
            if (c.done) return;
            if (c.child != null) { if (!c.child.done) return; c.child = null; }
            if (c.waitUntil >= 0) { if (Time.time < c.waitUntil) return; c.waitUntil = -1; }
            bool more;
            try { more = c.it.MoveNext(); }
            catch (Exception e) { Console.WriteLine("   COROUTINE EXCEPTION: " + e); exceptions++; c.done = true; return; }
            if (!more) { c.done = true; return; }
            object y = c.it.Current;
            if (y is Coroutine) c.child = (Coroutine)y;
            else if (y is WaitForSeconds) c.waitUntil = Time.time + ((WaitForSeconds)y).seconds;
        }
        public static void Step()
        {
            foreach (var c in list.ToArray()) { if (c.owner != null && c.owner.destroyed) { c.done = true; continue; } Advance(c); }
            list.RemoveAll(c => c.done);
        }
    }
    public class YieldInstruction { }
    public class WaitForSeconds : YieldInstruction { internal float seconds; public WaitForSeconds(float s) { seconds = s; } }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class WaitForFixedUpdate : YieldInstruction { }
    public abstract class CustomYieldInstruction : IEnumerator { public abstract bool keepWaiting { get; } public object Current => null; public bool MoveNext() => keepWaiting; public void Reset() { } }
    public class WaitForSecondsRealtime : CustomYieldInstruction { public WaitForSecondsRealtime(float s) { } public override bool keepWaiting => false; }
    public class WaitUntil : CustomYieldInstruction { public WaitUntil(Func<bool> p) { } public override bool keepWaiting => false; }
    public class WaitWhile : CustomYieldInstruction { public WaitWhile(Func<bool> p) { } public override bool keepWaiting => false; }

    public sealed class GameObject : Object
    {
        internal List<Component> components = new List<Component>();
        // Every game object ever made (the simulation counts the ones it is interested in).
        public static readonly List<GameObject> all = new List<GameObject>();
        public GameObject() { Init(); }
        public GameObject(string name) { this.name = name; Init(); }
        public GameObject(string name, params Type[] components) { this.name = name; Init(); }
        private void Init()
        {
            var t = new Transform();
            t.gameObject = this; t.transform = t;
            t.scaleInit();
            components.Add(t);
            transform = t;
            all.Add(this);
        }
        public Transform transform { get; private set; }
        public bool activeSelf { get; private set; } = true;
        public bool activeInHierarchy => activeSelf && !destroyed;
        public int layer { get; set; }
        public string tag { get; set; }
        public Scene scene { get; }
        public void SetActive(bool b) { activeSelf = b; }
        public T AddComponent<T>() where T : Component
        {
            T c = Activator.CreateInstance<T>();
            c.gameObject = this; c.transform = transform;
            components.Add(c);
            return c;
        }
        public Component AddComponent(Type t) => null;
        public T GetComponent<T>() { foreach (var c in components) if (!c.destroyed && c is T) return (T)(object)c; return default(T); }
        public Component GetComponent(Type t) => null;
        public bool TryGetComponent<T>(out T c) { c = GetComponent<T>(); return c != null; }
        public T GetComponentInChildren<T>() { var a = GetComponentsInChildren<T>(); return a.Length > 0 ? a[0] : default(T); }
        public T GetComponentInChildren<T>(bool includeInactive) => GetComponentInChildren<T>();
        public T GetComponentInParent<T>() => default(T);
        public T[] GetComponents<T>() { var l = new List<T>(); foreach (var c in components) if (!c.destroyed && c is T) l.Add((T)(object)c); return l.ToArray(); }
        public T[] GetComponentsInChildren<T>() { var l = new List<T>(); Collect(this, l); return l.ToArray(); }
        public T[] GetComponentsInChildren<T>(bool includeInactive) => GetComponentsInChildren<T>();
        private static void Collect<T>(GameObject g, List<T> l)
        {
            foreach (var c in g.components) if (!c.destroyed && c is T) l.Add((T)(object)c);
            foreach (var ch in g.transform.children) if (!ch.gameObject.destroyed) Collect(ch.gameObject, l);
        }
        public bool CompareTag(string t) => true;
        public static GameObject Find(string n) => all.Find(g => g != null && !g.destroyed && g.name == n);
        public static GameObject FindWithTag(string t) => null;
        public static GameObject FindGameObjectWithTag(string t) => all.Find(g => g != null && !g.destroyed && g.tag == t);
        public static GameObject[] FindGameObjectsWithTag(string t) => null;
        public static GameObject CreatePrimitive(PrimitiveType t) => null;
        public void SendMessage(string m) { }
        public void SendMessage(string m, object o) { }
        public void SendMessage(string m, object o, SendMessageOptions op) { }
        public void BroadcastMessage(string m) { }
    }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public enum SendMessageOptions { RequireReceiver, DontRequireReceiver }

    public class Transform : Component, IEnumerable
    {
        internal List<Transform> children = new List<Transform>();
        internal void scaleInit() { localScale = Vector3.one; }
        public Vector3 localPosition { get; set; }
        public Vector3 position
        {
            get { return _parent == null ? localPosition : _parent.position + localPosition; }
            set { localPosition = _parent == null ? value : value - _parent.position; }
        }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 lossyScale
        {
            get
            {
                if (_parent == null) return localScale;
                Vector3 a = _parent.lossyScale, b = localScale;
                return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
            }
        }
        public Vector3 eulerAngles { get; set; }
        public Vector3 localEulerAngles { get; set; }
        public Vector3 right { get; set; }
        public Vector3 up { get; set; }
        public Vector3 forward { get; set; }
        private Transform _parent;
        public Transform parent { get { return _parent; } set { SetParent(value); } }
        public Transform root { get; }
        public int childCount => children.Count;
        public Matrix4x4 localToWorldMatrix { get; }
        public Matrix4x4 worldToLocalMatrix { get; }
        public void SetParent(Transform p) { SetParent(p, true); }
        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (_parent != null) _parent.children.Remove(this);
            _parent = p;
            if (p != null) p.children.Add(this);
        }
        public Transform GetChild(int i) => children[i];
        public Transform Find(string n) => null;
        public void SetAsFirstSibling() { }
        public void SetAsLastSibling() { }
        public void SetSiblingIndex(int i) { }
        public int GetSiblingIndex() => 0;
        public void DetachChildren() { }
        public void Translate(Vector3 v) { }
        public void Translate(float x, float y, float z) { }
        public void Translate(Vector3 v, Space s) { }
        public void Rotate(Vector3 e) { }
        public void Rotate(float x, float y, float z) { }
        public void Rotate(Vector3 axis, float angle) { }
        public void RotateAround(Vector3 p, Vector3 a, float ang) { }
        public void LookAt(Transform t) { }
        public void LookAt(Vector3 t) { }
        public Vector3 TransformPoint(Vector3 p) => p;
        public Vector3 InverseTransformPoint(Vector3 p) => p;
        public Vector3 TransformDirection(Vector3 p) => p;
        public Vector3 InverseTransformDirection(Vector3 p) => p;
        public Vector3 TransformVector(Vector3 p) => p;
        public bool IsChildOf(Transform t) => true;
        public IEnumerator GetEnumerator() => children.GetEnumerator();
    }
    public enum Space { World, Self }
    public struct Matrix4x4 { public Vector3 MultiplyPoint(Vector3 v) => v; public Vector3 MultiplyPoint3x4(Vector3 v) => v; public Vector3 MultiplyVector(Vector3 v) => v; public static Matrix4x4 identity => default(Matrix4x4); }

    // ---------------------------------------------------------------- statics
    public static class Time
    {
        public static float deltaTime { get; set; }
        public static float unscaledDeltaTime { get; set; }
        public static float fixedDeltaTime { get; set; }
        public static float time { get; set; }
        public static float unscaledTime { get; set; }
        public static float timeScale { get; set; }
        public static float realtimeSinceStartup { get; set; }
        public static int frameCount { get; set; }
        public static float smoothDeltaTime { get; }
        public static double timeAsDouble { get; }
    }

    public enum KeyCode
    {
        None = 0, Backspace = 8, Tab = 9, Clear = 12, Return = 13, Pause = 19, Escape = 27, Space = 32, Exclaim = 33, DoubleQuote = 34, Hash = 35, Dollar = 36,
        Ampersand = 38, Quote = 39, LeftParen = 40, RightParen = 41, Asterisk = 42, Plus = 43, Comma = 44, Minus = 45, Period = 46, Slash = 47,
        Alpha0 = 48, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9, Colon = 58, Semicolon = 59, Less = 60, Equals = 61, Greater = 62, Question = 63, At = 64,
        LeftBracket = 91, Backslash = 92, RightBracket = 93, Caret = 94, Underscore = 95, BackQuote = 96,
        A = 97, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Delete = 127, Keypad0 = 256, Keypad1, Keypad2, Keypad3, Keypad4, Keypad5, Keypad6, Keypad7, Keypad8, Keypad9, KeypadPeriod, KeypadDivide, KeypadMultiply, KeypadMinus, KeypadPlus, KeypadEnter, KeypadEquals,
        UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276, Insert = 277, Home = 278, End = 279, PageUp = 280, PageDown = 281,
        F1 = 282, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, F13, F14, F15,
        Numlock = 300, CapsLock = 301, ScrollLock = 302, RightShift = 303, LeftShift = 304, RightControl = 305, LeftControl = 306, RightAlt = 307, LeftAlt = 308,
        Mouse0 = 323, Mouse1 = 324, Mouse2 = 325, Mouse3 = 326, Mouse4 = 327, Mouse5 = 328, Mouse6 = 329
    }

    public static class Input
    {
        public static HashSet<KeyCode> held = new HashSet<KeyCode>();
        public static HashSet<KeyCode> pressed = new HashSet<KeyCode>();
        public static bool GetKey(KeyCode k) => held.Contains(k);
        public static bool GetKeyDown(KeyCode k) => pressed.Contains(k);
        public static HashSet<KeyCode> released = new HashSet<KeyCode>(); public static bool GetKeyUp(KeyCode k) => released.Contains(k);
        public static bool GetKey(string k) => false;
        public static bool GetKeyDown(string k) => false;
        public static bool GetKeyUp(string k) => false;
        public static bool GetButton(string b) => false;
        public static bool GetButtonDown(string b) => false;
        public static bool GetButtonUp(string b) => false;
        public static float GetAxis(string a) => 0;
        public static float GetAxisRaw(string a) => 0;
        public static bool GetMouseButton(int b) => false;
        public static bool GetMouseButtonDown(int b) => false;
        public static bool GetMouseButtonUp(int b) => false;
        public static Vector3 mousePosition { get; }
        public static bool anyKey { get; }
        public static bool anyKeyDown { get; }
        public static string inputString { get; }
        public static int touchCount { get; }
        public static Vector2 mouseScrollDelta { get; }
    }

    public static class Debug
    {
        public static void Log(object o) { }
        public static void Log(object o, Object c) { }
        public static List<string> warnings = new List<string>();
        public static void LogWarning(object o) { warnings.Add(o != null ? o.ToString() : ""); }
        public static void LogWarning(object o, Object c) { }
        public static void LogError(object o) { }
        public static void LogError(object o, Object c) { }
        public static void LogFormat(string f, params object[] a) { }
        public static void LogWarningFormat(string f, params object[] a) { }
        public static void LogErrorFormat(string f, params object[] a) { }
        public static void DrawLine(Vector3 a, Vector3 b) { }
        public static void DrawLine(Vector3 a, Vector3 b, Color c) { }
        public static void DrawLine(Vector3 a, Vector3 b, Color c, float d) { }
        public static void DrawRay(Vector3 a, Vector3 b, Color c) { }
        public static void Assert(bool c) { }
    }

    public static class Application
    {
        public static bool isPlaying { get; }
        public static bool isEditor { get; }
        public static int targetFrameRate { get; set; }
        public static string version { get; }
        public static string dataPath { get; } = "/tmp/offbeat_check/Assets";
        public static string persistentDataPath { get; }
        public static bool CanStreamedLevelBeLoaded(string n) => true;
        public static void Quit() { }
        public static void Quit(int code) { }
        public static RuntimePlatform platform { get; }
        public static bool runInBackground { get; set; }
        public static string productName { get; }
    }
    public enum RuntimePlatform { WindowsEditor, WindowsPlayer, OSXEditor, OSXPlayer, LinuxEditor, LinuxPlayer, WebGLPlayer, Android, IPhonePlayer }

    public static class Screen
    {
        public static int width { get; }
        public static int height { get; }
        public static bool fullScreen { get; set; }
        public static Resolution currentResolution { get; }
        public static void SetResolution(int w, int h, bool fs) { }
    }
    public struct Resolution { public int width, height, refreshRate; }

    public static class Random
    {
        // Off (every number is the same, so runs repeat exactly) unless a test calls Seed.
        private static System.Random real;
        public static void Seed(int seed) { real = new System.Random(seed); }
        public static void Unseed() { real = null; }
        public static float value => real == null ? 0f : (float)real.NextDouble();
        public static Vector2 insideUnitCircle { get; }
        public static Vector3 insideUnitSphere { get; }
        public static Vector2 onUnitCircle => default(Vector2);
        public static float Range(float a, float b) => real == null ? a : a + (b - a) * (float)real.NextDouble();
        public static int Range(int a, int b) => real == null ? a : real.Next(a, b);
        public static void InitState(int s) { }
        public static Quaternion rotation { get; }
        public static Color ColorHSV() => Color.white;
        public static Color ColorHSV(float a, float b, float c, float d, float e, float f) => Color.white;
        public static State state { get; set; }
        public struct State { }
    }

    public static class Resources
    {
        public static Func<string, Type, Object> Loader;
        public static T Load<T>(string p) where T : Object => Loader != null ? (T)Loader(p, typeof(T)) : null;
        public static Object Load(string p) => null;
        public static T[] LoadAll<T>(string p) where T : Object => null;
        public static T[] FindObjectsOfTypeAll<T>() where T : Object => null;
        public static void UnloadUnusedAssets() { }
    }

    public static class Gizmos
    {
        public static Color color { get; set; }
        public static void DrawLine(Vector3 a, Vector3 b) { }
        public static void DrawWireCube(Vector3 a, Vector3 b) { }
        public static void DrawCube(Vector3 a, Vector3 b) { }
        public static void DrawWireSphere(Vector3 a, float r) { }
        public static void DrawSphere(Vector3 a, float r) { }
    }

    public static class Graphics
    {
        public static void Blit(Texture src, RenderTexture dst) { var t = (Texture2D)src; for (int i = 0; i < t.px.Length; i++) dst.px[i] = t.px[i]; }
        public static void Blit(Texture src, RenderTexture dst, Material m) { }
        public static void DrawTexture(Rect r, Texture t) { }
    }
}
