using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextureWrapMode { Repeat, Clamp, Mirror, MirrorOnce }
    public enum TextureFormat { Alpha8, ARGB4444, RGB24, RGBA32, ARGB32, RGB565, R16, DXT1, DXT5, RGBA4444, BGRA32, RHalf, RGHalf, RGBAHalf, RFloat, RGFloat, RGBAFloat }
    public enum RenderTextureFormat { ARGB32, Depth, ARGBHalf, Shadowmap, RGB565, ARGB4444, ARGB1555, Default, ARGB2101010, DefaultHDR, ARGB64, ARGBFloat, RGFloat, RGHalf, RFloat, RHalf, R8 }
    public enum SpriteMeshType { FullRect, Tight }
    public enum SpriteMaskInteraction { None, VisibleInsideMask, VisibleOutsideMask }
    public enum SpriteDrawMode { Simple, Sliced, Tiled }
    public enum RigidbodyType2D { Dynamic, Kinematic, Static }
    public enum ForceMode2D { Force, Impulse }
    public enum CollisionDetectionMode2D { None, Discrete, Continuous }
    public enum RigidbodyInterpolation2D { None, Interpolate, Extrapolate }
    [Flags] public enum RigidbodyConstraints2D { None = 0, FreezePositionX = 1, FreezePositionY = 2, FreezeRotation = 4, FreezePosition = 3, FreezeAll = 7 }

    public class Texture : Object
    {
        public int width { get; set; }
        public int height { get; set; }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
        public int anisoLevel { get; set; }
        public Vector2 texelSize { get; }
    }

    public class Texture2D : Texture
    {
        internal Color32[] px;          // bottom row first, like Unity
        public Texture2D(int w, int h) { width = w; height = h; px = new Color32[w * h]; }
        public Texture2D(int w, int h, TextureFormat f, bool mip) : this(w, h) { }
        public Texture2D(int w, int h, TextureFormat f, bool mip, bool linear) : this(w, h) { }
        public Color[] GetPixels() => null;
        public Color[] GetPixels(int x, int y, int w, int h) => null;
        public Color32[] GetPixels32() { return (Color32[])px.Clone(); }
        public Color GetPixel(int x, int y) => default(Color);
        public void SetPixel(int x, int y, Color c) { }
        public void SetPixels(Color[] c) { }
        public void SetPixels32(Color32[] c) { if (c.Length != px.Length) throw new ArgumentException("size"); px = (Color32[])c.Clone(); }
        public void SetPixels(int x, int y, int w, int h, Color[] c) { }
        public void Apply() { }
        public void Apply(bool mip) { }
        public void ReadPixels(Rect r, int x, int y)
        {
            var rt = RenderTexture.active;
            if (rt == null) throw new InvalidOperationException("no active RT");
            for (int j = 0; j < (int)r.height; j++)
                for (int i = 0; i < (int)r.width; i++)
                    px[(y + j) * width + (x + i)] = rt.px[((int)r.y + j) * rt.width + ((int)r.x + i)];
        }
        public bool isReadable { get; }
        public TextureFormat format { get; }
        public static Texture2D whiteTexture { get; }
        public static Texture2D blackTexture { get; }
    }

    public class RenderTexture : Texture
    {
        internal Color32[] px;
        public RenderTexture(int w, int h, int depth) { width = w; height = h; px = new Color32[w * h]; }
        public RenderTexture(int w, int h, int depth, RenderTextureFormat f) : this(w, h, depth) { }
        public static RenderTexture active { get; set; }
        public static RenderTexture GetTemporary(int w, int h) => new RenderTexture(w, h, 0);
        public static RenderTexture GetTemporary(int w, int h, int depth) => new RenderTexture(w, h, depth);
        public static RenderTexture GetTemporary(int w, int h, int depth, RenderTextureFormat f) => new RenderTexture(w, h, depth);
        public static void ReleaseTemporary(RenderTexture t) { }
        public void Release() { }
        public bool Create() => true;
    }

    public class Shader : Object { public static Shader Find(string n) => null; public static int PropertyToID(string n) => 0; }

    public class Material : Object
    {
        public Material(Shader s) { }
        public Material(Material m) { }
        public Shader shader { get; set; }
        public Color color { get; set; }
        public Texture mainTexture { get; set; }
        public int renderQueue { get; set; }
        public void SetColor(string n, Color c) { }
        public void SetColor(int n, Color c) { }
        public void SetFloat(string n, float f) { }
        public void SetFloat(int n, float f) { }
        public void SetInt(string n, int f) { }
        public void SetTexture(string n, Texture t) { }
        public void SetVector(string n, Vector4 v) { }
        public float GetFloat(string n) => 0;
        public Color GetColor(string n) => default(Color);
        public bool HasProperty(string n) => true;
        public void EnableKeyword(string k) { }
        public void DisableKeyword(string k) { }
    }

    public class Sprite : Object
    {
        internal Texture2D tex; internal Rect rc; internal Vector2 piv; internal float ppu = 100;
        public Texture2D texture => tex;
        public Rect rect => rc;
        public Bounds bounds
        {
            get
            {
                // like Unity: bounds in units, centred on the pivot's origin
                float w = rc.width / ppu, h = rc.height / ppu;
                float cx = (0.5f - piv.x) * w, cy = (0.5f - piv.y) * h;
                return new Bounds(new Vector3(cx, cy, 0), new Vector3(w, h, 0));
            }
        }
        public Vector2 pivot => new Vector2(piv.x * rc.width, piv.y * rc.height);
        public float pixelsPerUnit => ppu;
        public Rect textureRect => rc;
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot) => Create(t, r, pivot, 100f);
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu) => Create(t, r, pivot, ppu, 0);
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu, uint extrude) => Create(t, r, pivot, ppu, extrude, SpriteMeshType.Tight);
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu, uint extrude, SpriteMeshType m)
        {
            if (r.x < 0 || r.y < 0 || r.x + r.width > t.width || r.y + r.height > t.height || r.width <= 0 || r.height <= 0)
                throw new ArgumentException("Sprite rect outside texture: " + r.x + "," + r.y + "," + r.width + "," + r.height + " tex " + t.width + "x" + t.height);
            var s = new Sprite(); s.tex = t; s.rc = r; s.piv = pivot; s.ppu = ppu; s.name = "sprite";
            return s;
        }
        public int GetPhysicsShapeCount() => 0;
        public int GetPhysicsShape(int i, List<Vector2> l) => 0;
        public Vector2[] vertices { get; }
        public ushort[] triangles { get; }
    }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public Material material { get; set; }
        private static readonly Material defaultMaterial = new Material((Shader)null);
        private Material sharedMat;
        // Unity gives every renderer the shared default sprite material.
        public Material sharedMaterial { get { return sharedMat ?? defaultMaterial; } set { sharedMat = value; } }
        public Material[] materials { get; set; }
        public Material[] sharedMaterials { get; set; }
        public int sortingOrder { get; set; }
        public string sortingLayerName { get; set; }
        public int sortingLayerID { get; set; }
        public Bounds bounds { get; }
        public bool isVisible { get; }
        public void SetPropertyBlock(MaterialPropertyBlock b) { }
    }
    public class MaterialPropertyBlock { public void SetColor(string n, Color c) { } public void SetFloat(string n, float f) { } public void SetTexture(string n, Texture t) { } public void Clear() { } }

    public class SpriteRenderer : Renderer
    {
        public Sprite sprite { get; set; }
        public Color color { get; set; } = new Color(1f, 1f, 1f, 1f);
        public bool flipX { get; set; }
        public bool flipY { get; set; }
        public SpriteMaskInteraction maskInteraction { get; set; }
        public Vector2 size { get; set; }
        public SpriteDrawMode drawMode { get; set; }
    }

    public class SpriteMask : Renderer
    {
        public Sprite sprite { get; set; }
        public float alphaCutoff { get; set; }
        public bool isCustomRangeActive { get; set; }
        public int frontSortingOrder { get; set; }
        public int backSortingOrder { get; set; }
        public int frontSortingLayerID { get; set; }
        public int backSortingLayerID { get; set; }
    }

    public class LineRenderer : Renderer
    {
        public int positionCount { get; set; }
        public float startWidth { get; set; }
        public float endWidth { get; set; }
        public bool loop { get; set; }
        public bool useWorldSpace { get; set; }
        public Color startColor { get; set; }
        public Color endColor { get; set; }
        public void SetPosition(int i, Vector3 p) { }
        public void SetPositions(Vector3[] p) { }
    }

    public class Camera : Behaviour
    {
        public static Camera main { get; }
        public float orthographicSize { get; set; }
        public bool orthographic { get; set; }
        public float aspect { get; set; }
        public Color backgroundColor { get; set; }
        public Rect rect { get; set; }
        public Rect pixelRect { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Vector3 WorldToScreenPoint(Vector3 p) => p;
        public Vector3 ScreenToWorldPoint(Vector3 p) => p;
        public Vector3 WorldToViewportPoint(Vector3 p) => p;
        public Vector3 ViewportToWorldPoint(Vector3 p) => p;
    }
    public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }

    // ---------------------------------------------------------------- physics 2D
    public class Rigidbody2D : Component
    {
        public Vector2 position { get; set; }
        public float rotation { get; set; }
        public Vector2 velocity { get; set; }
        public Vector2 linearVelocity { get; set; }
        public float angularVelocity { get; set; }
        public float gravityScale { get; set; }
        public float mass { get; set; }
        public float drag { get; set; }
        public float linearDamping { get; set; }
        public RigidbodyType2D bodyType { get; set; }
        public bool simulated { get; set; }
        public bool isKinematic { get; set; }
        public RigidbodyConstraints2D constraints { get; set; }
        public CollisionDetectionMode2D collisionDetectionMode { get; set; }
        public RigidbodyInterpolation2D interpolation { get; set; }
        public void MovePosition(Vector2 p) { }
        public void MoveRotation(float a) { }
        public void AddForce(Vector2 f) { }
        public void AddForce(Vector2 f, ForceMode2D m) { }
        public void Sleep() { }
        public void WakeUp() { }
    }

    public class Collider2D : Behaviour
    {
        public bool isTrigger { get; set; }
        public Vector2 offset { get; set; }
        public Bounds bounds { get; }
        public Rigidbody2D attachedRigidbody { get; }
        public bool OverlapPoint(Vector2 p) => false;
        public bool IsTouching(Collider2D c) => false;
        public ColliderDistance2D Distance(Collider2D c) => default(ColliderDistance2D);
        public Vector2 ClosestPoint(Vector2 p) => p;
        public int OverlapCollider(ContactFilter2D f, Collider2D[] r) => 0;
        public int GetContacts(Collider2D[] c) => 0;
        public bool usedByEffector { get; set; }
        public bool usedByComposite { get; set; }
        public PhysicsMaterial2D sharedMaterial { get; set; }
    }
    public class PhysicsMaterial2D : Object { }
    public struct ColliderDistance2D { public bool isOverlapped; public float distance; public Vector2 pointA; public Vector2 pointB; public Vector2 normal; }
    public struct ContactFilter2D { public ContactFilter2D NoFilter() => this; public bool useTriggers; public bool useLayerMask; public LayerMask layerMask; }
    public class BoxCollider2D : Collider2D { public Vector2 size { get; set; } public float edgeRadius { get; set; } }
    public class CircleCollider2D : Collider2D { public float radius { get; set; } }
    public class CapsuleCollider2D : Collider2D { public Vector2 size { get; set; } }
    public class PolygonCollider2D : Collider2D
    {
        public int pathCount { get; set; }
        public void SetPath(int i, Vector2[] p) { }
        public void SetPath(int i, List<Vector2> p) { }
        public Vector2[] GetPath(int i) => null;
        public int GetPath(int i, List<Vector2> l) => 0;
        public Vector2[] points { get; set; }
        public int GetTotalPointCount() => 0;
    }
    public class EdgeCollider2D : Collider2D { public Vector2[] points { get; set; } }
    public class CompositeCollider2D : Collider2D { }

    public class Collision2D
    {
        public Collider2D collider { get; }
        public Collider2D otherCollider { get; }
        public Rigidbody2D rigidbody { get; }
        public GameObject gameObject { get; }
        public Transform transform { get; }
        public ContactPoint2D[] contacts { get; }
        public Vector2 relativeVelocity { get; }
        public int contactCount { get; }
        public ContactPoint2D GetContact(int i) => default(ContactPoint2D);
    }
    public struct ContactPoint2D { public Vector2 point; public Vector2 normal; public Collider2D collider; public Collider2D otherCollider; }

    public struct RaycastHit2D
    {
        public Collider2D collider { get; }
        public Vector2 point { get; }
        public Vector2 normal { get; }
        public float distance { get; }
        public Transform transform { get; }
        public static implicit operator bool(RaycastHit2D h) => false;
    }

    public static class Physics2D
    {
        public static Vector2 gravity { get; set; }
        public static bool queriesHitTriggers { get; set; }
        public static bool autoSyncTransforms { get; set; }
        public static void IgnoreCollision(Collider2D a, Collider2D b) { }
        public static void IgnoreCollision(Collider2D a, Collider2D b, bool i) { }
        public static void IgnoreLayerCollision(int a, int b) { }
        public static void IgnoreLayerCollision(int a, int b, bool i) { }
        public static RaycastHit2D Raycast(Vector2 o, Vector2 d) => default(RaycastHit2D);
        public static RaycastHit2D Raycast(Vector2 o, Vector2 d, float dist) => default(RaycastHit2D);
        public static RaycastHit2D Raycast(Vector2 o, Vector2 d, float dist, int mask) => default(RaycastHit2D);
        public static Collider2D OverlapPoint(Vector2 p) => null;
        public static Collider2D OverlapPoint(Vector2 p, int mask) => null;
        public static Collider2D OverlapCircle(Vector2 p, float r) => null;
        public static Collider2D OverlapCircle(Vector2 p, float r, int mask) => null;
        public static Collider2D[] OverlapCircleAll(Vector2 p, float r) => null;
        public static Collider2D[] OverlapCircleAll(Vector2 p, float r, int mask) => null;
        public static Collider2D OverlapBox(Vector2 p, Vector2 s, float a) => null;
        public static Collider2D OverlapBox(Vector2 p, Vector2 s, float a, int mask) => null;
        public static Collider2D[] OverlapBoxAll(Vector2 p, Vector2 s, float a) => null;
        public static Collider2D[] OverlapBoxAll(Vector2 p, Vector2 s, float a, int mask) => null;
        public static Collider2D OverlapArea(Vector2 a, Vector2 b) => null;
        public static Collider2D[] OverlapAreaAll(Vector2 a, Vector2 b) => null;
        public static int OverlapCollider(Collider2D c, ContactFilter2D f, Collider2D[] r) => 0;
        public static int OverlapCollider(Collider2D c, ContactFilter2D f, List<Collider2D> r) => 0;
        public static ColliderDistance2D Distance(Collider2D a, Collider2D b) => default(ColliderDistance2D);
        public static void SyncTransforms() { }
    }

    // ---------------------------------------------------------------- audio
    public enum AudioDataLoadState { Unloaded, Loading, Loaded, Failed }

    public class AudioClip : Object
    {
        public float length { get; set; }
        public int samples { get; set; }
        public int frequency { get; set; }
        public int channels { get; set; }
        public AudioDataLoadState loadState { get; set; }
        // Like Unity: asking for the data starts a load (the tests decide when it finishes).
        public bool LoadAudioData() { if (loadState == AudioDataLoadState.Unloaded) loadState = AudioDataLoadState.Loading; return true; }
        public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream)
        {
            var c = new AudioClip { samples = lengthSamples, channels = channels, frequency = frequency, length = lengthSamples / (float)frequency, loadState = AudioDataLoadState.Loaded };
            c.name = name;
            return c;
        }
        public float[] data;
        public bool SetData(float[] d, int offsetSamples) { data = d; return true; }
    }

    public class AudioSource : Behaviour
    {
        public AudioClip clip { get; set; }
        public float volume { get; set; }
        public float pitch { get; set; }
        public bool ignoreListenerPause { get; set; }
        public bool loop { get; set; }
        public bool mute { get; set; }
        public bool playOnAwake { get; set; }
        public bool isPlaying { get; set; }
        public float time { get; set; }
        public int timeSamples { get; set; }
        public float spatialBlend { get; set; }
        // What the tests look at (not part of Unity).
        public double scheduledStart = -1;
        public AudioDataLoadState loadStateWhenScheduled = AudioDataLoadState.Failed;
        public int stopCount;
        public static List<double> oneShotLog = new List<double>();
        public void Play() { isPlaying = true; }
        public void Play(ulong delay) { isPlaying = true; }
        public void PlayDelayed(float d) { isPlaying = true; }
        public List<double> scheduledLog = new List<double>();      // every time PlayScheduled was called (not part of Unity)
        public List<double> scheduledCalledAt = new List<double>();   // the audio time of each PlayScheduled call (not part of Unity)
        public void PlayScheduled(double t) { scheduledLog.Add(t); scheduledCalledAt.Add(AudioSettings.dspTime); scheduledStart = t; loadStateWhenScheduled = clip != null ? clip.loadState : AudioDataLoadState.Failed; isPlaying = true; }
        public void SetScheduledStartTime(double t) { }
        public void SetScheduledEndTime(double t) { }
        public void Pause() { }
        public void UnPause() { }
        public void Stop() { isPlaying = false; stopCount++; scheduledStart = -1; timeSamples = 0; }
        public void PlayOneShot(AudioClip c) { oneShotLog.Add(AudioSettings.dspTime); }
        public void PlayOneShot(AudioClip c, float v) { oneShotLog.Add(AudioSettings.dspTime); }
        public static void PlayClipAtPoint(AudioClip c, Vector3 p) { }
        public static void PlayClipAtPoint(AudioClip c, Vector3 p, float v) { }
    }

    public static class AudioSettings
    {
        public static double dspTime { get; set; }
        public static int outputSampleRate { get; }
    }

    public class AudioListener : Behaviour { public static float volume { get; set; } public static bool pause { get; set; } }

    // ---------------------------------------------------------------- events / scenes
    public struct Scene { public string name { get; } public int buildIndex { get; } public bool isLoaded { get; } }
}

namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public delegate void UnityAction<T0>(T0 a);
    public delegate void UnityAction<T0, T1>(T0 a, T1 b);
    public class UnityEventBase { }
    public class UnityEvent : UnityEventBase
    {
        public void AddListener(UnityAction a) { }
        public void RemoveListener(UnityAction a) { }
        public void RemoveAllListeners() { }
        public void Invoke() { }
    }
    public class UnityEvent<T0> : UnityEventBase
    {
        public void AddListener(UnityAction<T0> a) { }
        public void RemoveListener(UnityAction<T0> a) { }
        public void RemoveAllListeners() { }
        public void Invoke(T0 a) { }
    }
}

namespace UnityEngine.SceneManagement
{
    public enum LoadSceneMode { Single, Additive }
    public static class SceneManager
    {
        public static Scene GetActiveScene() => default(Scene);
        public static void LoadScene(string n) { }
        public static void LoadScene(int i) { }
        public static void LoadScene(string n, LoadSceneMode m) { }
        public static AsyncOperation LoadSceneAsync(string n) => null;
        public static AsyncOperation LoadSceneAsync(int i) => null;
        public static int sceneCountInBuildSettings { get; }
    }
}

namespace UnityEngine
{
    public class AsyncOperation : YieldInstruction { public bool isDone { get; } public float progress { get; } public bool allowSceneActivation { get; set; } }
}

namespace UnityEngine
{
    public class UnityException : Exception { public UnityException() { } public UnityException(string m) : base(m) { } }
    public static class PlayerPrefs
    {
        // a real store (the tests start every run with DeleteAll)
        static readonly Dictionary<string, object> store = new Dictionary<string, object>();
        public static int GetInt(string k, int d) => store.ContainsKey(k) ? (int)store[k] : d;
        public static int GetInt(string k) => GetInt(k, 0);
        public static void SetInt(string k, int v) { store[k] = v; }
        public static float GetFloat(string k, float d) => store.ContainsKey(k) ? (float)store[k] : d;
        public static void SetFloat(string k, float v) { store[k] = v; }
        public static string GetString(string k, string d) => store.ContainsKey(k) ? (string)store[k] : d;
        public static void SetString(string k, string v) { store[k] = v; }
        public static bool HasKey(string k) => store.ContainsKey(k);
        public static void DeleteKey(string k) { store.Remove(k); }
        public static void DeleteAll() { store.Clear(); }
        public static void Save() { }
    }
    public enum ScaleMode { StretchToFill, ScaleAndCrop, ScaleToFit }
    public class GUIStyleState { public Color textColor; }
    public class GUIStyle
    {
        public int fontSize;
        public GUIStyleState normal = new GUIStyleState();
        public GUIStyle() { }
        public GUIStyle(GUIStyle other) { }
    }
    public class GUISkin { public GUIStyle label = new GUIStyle(); }
    public static class Cursor { public static bool visible { get; set; } }
    public static class GUI
    {
        public static Color color { get; set; }
        public static int depth { get; set; }
        public static GUISkin skin { get; } = new GUISkin();
        public static void DrawTexture(Rect r, Texture t) { }
        public static void DrawTexture(Rect r, Texture t, ScaleMode m) { }
        public static void DrawTexture(Rect r, Texture t, ScaleMode m, bool alpha) { }
        public static void Label(Rect r, string text) { }
        public static void Label(Rect r, string text, GUIStyle style) { }
    }
    public struct SortingLayer { public static int NameToID(string n) => 0; }
}
