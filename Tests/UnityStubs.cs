// Minimal UnityEngine / UnityEngine.UI / UnityEditor stubs so the Unity-layer
// scripts can be syntax/type-checked with plain .NET on Linux (no Unity here).
// This catches compile errors; it does NOT prove runtime behaviour in Unity.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static void Destroy(Object o) { }
        public static T FindObjectOfType<T>() where T : Object { return null; }
        public static void DontDestroyOnLoad(Object o) { }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0, 0); } }
        public Vector2 normalized { get { float m = (float)Math.Sqrt(x * x + y * y); return m == 0 ? zero : new Vector2(x / m, y / m); } }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator -(Vector2 a) { return new Vector2(-a.x, -a.y); }
        public static Vector2 operator *(Vector2 a, float d) { return new Vector2(a.x * d, a.y * d); }
        public static implicit operator Vector3(Vector2 v) { return new Vector3(v.x, v.y, 0); }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0; }
        public static Vector3 operator *(Vector3 a, float d) { return new Vector3(a.x*d, a.y*d, a.z*d); }
        public static Vector3 zero { get { return new Vector3(0, 0, 0); } }
        public static Vector3 one { get { return new Vector3(1, 1, 1); } }
    }

    public struct Quaternion
    {
        public static Quaternion Euler(float x, float y, float z) { return new Quaternion(); }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1; }
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1, 1, 1); } }
        public static Color black { get { return new Color(0, 0, 0); } }
        public static Color Lerp(Color a, Color b, float t) { return a; }
        public static Color HSVToRGB(float h, float s, float v) { return white; }
        public static Color operator *(Color c, float d) { return new Color(c.r * d, c.g * d, c.b * d, c.a); }
    }

    public struct Rect
    {
        public float x, y, width, height;
        public float xMin { get { return x; } }
        public float xMax { get { return x + width; } }
        public float yMin { get { return y; } }
        public float yMax { get { return y + height; } }
    }

    public struct RectOffset
    {
        public RectOffset(int l, int r, int t, int b) { }
    }

    public static class Mathf
    {
        public static float Sin(float f) { return (float)Math.Sin(f); }
        public static float Abs(float f) { return Math.Abs(f); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static float Repeat(float t, float length) { return t % length; }
        public static int Clamp(int v, int min, int max) { return v < min ? min : v > max ? max : v; }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; set; }
        public Transform transform { get { return gameObject != null ? gameObject.transform : null; } }
        public T GetComponent<T>() where T : class { return gameObject != null ? gameObject.GetComponent<T>() : null; }
        public T GetComponentInChildren<T>() where T : class { return GetComponent<T>(); }
        public T GetComponentInParent<T>() where T : class { return GetComponent<T>(); }
    }

    public class Behaviour : Component { public bool enabled = true; }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) { return new Coroutine(); }
    }

    public class Coroutine { }

    public class Transform : Component
    {
        public Vector3 localPosition, position, localScale = Vector3.one;
        public Quaternion rotation, localRotation;
        public int childCount { get { return 0; } }
        public Transform parent { get { return null; } }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public Transform GetChild(int i) { return null; }
        public Transform Find(string name) { return null; }
        public void LookAt(Vector3 target) { }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, offsetMin, offsetMax, pivot;
        public Rect rect { get { return new Rect { width = 100, height = 100 }; } }
    }

    public class GameObject : Object
    {
        public Transform transform { get; private set; }
        public string tag;
        public bool activeSelf { get; private set; }
        public GameObject(string name) : this(name, typeof(Transform)) { }
        public GameObject(string name, params Type[] components)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            activeSelf = true;
        }
        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T();
            c.gameObject = this;
            if (c is Transform) transform = (Transform)(object)c;
            return c;
        }
        public Component AddComponent(Type type) { return null; }
        public T GetComponent<T>() where T : class
        {
            if (typeof(T) == typeof(RectTransform)) return (T)(object)new RectTransform { gameObject = this };
            if (typeof(T) == typeof(Transform)) return (T)(object)transform;
            try { var c = Activator.CreateInstance<T>(); var comp = c as Component; if (comp != null) comp.gameObject = this; return c; }
            catch { return null; }
        }
        public T GetComponentInChildren<T>() where T : class { return GetComponent<T>(); }
        public void SetActive(bool value) { activeSelf = value; }
        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            return new GameObject(type.ToString());
        }
    }

    public enum PrimitiveType { Cube, Sphere, Cylinder, Capsule, Plane, Quad }

    public class Material : Object
    {
        public Color color;
        public Material(Shader shader) { }
        public void SetFloat(string name, float value) { }
        public void SetColor(string name, Color value) { }
        public void EnableKeyword(string keyword) { }
    }

    public class Shader : Object
    {
        public static Shader Find(string name) { return new Shader(); }
    }

    public class Renderer : Component { public Material material { get; set; } }
    public class MeshRenderer : Renderer { }
    public class Collider : Component { }
    public class BoxCollider : Collider { public Vector3 center, size; }
    public class CapsuleCollider : Collider { }
    public class SphereCollider : Collider { }

    public enum LightType { Directional, Point, Spot }
    public enum LightShadows { None, Soft, Hard }
    public class Light : Behaviour
    {
        public LightType type; public Color color; public float intensity, range;
        public LightShadows shadows;
    }

    public enum CameraClearFlags { SolidColor, Skybox }
    public class Camera : Behaviour
    {
        public static Camera main { get { return null; } }
        public CameraClearFlags clearFlags;
        public Color backgroundColor;
        public float fieldOfView;
        public Ray ScreenPointToRay(Vector2 pos) { return new Ray(); }
    }

    public class AudioListener : Behaviour { }

    public struct Ray { }
    public struct RaycastHit { public Collider collider; }

    public static class Physics
    {
        public static bool Raycast(Ray ray, out RaycastHit hit, float maxDistance)
        { hit = new RaycastHit(); return false; }
    }

    public class TextMesh : Component
    {
        public string text; public int fontSize; public float characterSize;
        public TextAnchor anchor; public Color color;
    }

    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }

    public static class Time { public static float deltaTime { get { return 0.016f; } } }
    public class WaitForSeconds { public WaitForSeconds(float seconds) { } }

    public enum ScreenOrientation { LandscapeLeft, LandscapeRight, Portrait }
    public static class Screen
    {
        public static ScreenOrientation orientation;
        public static int sleepTimeout;
        public static int width { get { return 1920; } }
        public static int height { get { return 1080; } }
        public static Rect safeArea { get { return new Rect { width = 1920, height = 1080 }; } }
    }
    public static class SleepTimeout { public const int NeverSleep = -1; }

    public static class Application
    {
        public static int targetFrameRate;
        public static bool isBatchMode { get { return false; } }
    }

    public enum TouchPhase { Began, Moved, Ended }
    public struct Touch { public TouchPhase phase; public Vector2 position; }
    public static class Input
    {
        public static bool GetMouseButtonDown(int button) { return false; }
        public static Vector2 mousePosition { get { return Vector2.zero; } }
        public static int touchCount { get { return 0; } }
        public static Touch GetTouch(int i) { return new Touch(); }
    }

    public static class PlayerPrefs
    {
        public static string GetString(string key, string defaultValue) { return defaultValue; }
        public static void SetString(string key, string value) { }
        public static void DeleteKey(string key) { }
        public static void Save() { }
    }

    public static class JsonUtility
    {
        public static string ToJson(object obj) { return "{}"; }
        public static T FromJson<T>(string json) { return default(T); }
    }

    public class Font : Object { }
    public static class Resources
    {
        public static T GetBuiltinResource<T>(string path) where T : Object { return null; }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
    }

    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad }
    [AttributeUsage(AttributeTargets.Method)]
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { }
    }

    namespace Rendering
    {
        public enum AmbientMode { Flat, Skybox }
    }

    public static class RenderSettings
    {
        public static Rendering.AmbientMode ambientMode;
        public static Color ambientLight;
    }
}

namespace UnityEngine.Events
{
    public class UnityEvent
    {
        public void AddListener(Action call) { }
    }
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : MonoBehaviour
    {
        public static EventSystem current { get { return null; } }
        public bool IsPointerOverGameObject() { return false; }
    }
    public class StandaloneInputModule : MonoBehaviour { }
    public class PointerEventData
    {
        public Vector2 position;
        public Camera pressEventCamera;
    }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
    public interface IDragHandler { void OnDrag(PointerEventData e); }
    public interface IPointerUpHandler { void OnPointerUp(PointerEventData e); }
}

namespace UnityEngine.UI
{
    using UnityEngine.Events;

    public class Graphic : MonoBehaviour
    {
        public Color color;
        public bool raycastTarget = true;
        public RectTransform rectTransform { get { return new RectTransform(); } }
        public virtual void SetVerticesDirty() { }
        protected virtual void OnPopulateMesh(VertexHelper vh) { }
    }

    public class VertexHelper
    {
        public int currentVertCount { get { return 0; } }
        public void Clear() { }
        public void AddVert(Vector3 position, Color color, Vector2 uv) { }
        public void AddTriangle(int a, int b, int c) { }
    }

    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera cam, out Vector2 local)
        { local = Vector2.zero; return true; }
    }

    public class Image : Graphic
    {
        public enum Type { Simple, Filled }
        public enum FillMethod { Horizontal, Vertical }
        public Type type; public FillMethod fillMethod; public float fillAmount;
    }

    public enum FontStyle { Normal, Bold }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }

    public class Text : Graphic
    {
        public Font font; public string text; public int fontSize;
        public TextAnchor alignment; public FontStyle fontStyle;
        public HorizontalWrapMode horizontalOverflow;
        public VerticalWrapMode verticalOverflow;
    }

    public struct ColorBlock
    {
        public Color normalColor, highlightedColor, pressedColor, disabledColor;
    }

    public class Button : MonoBehaviour
    {
        public UnityEvent onClick = new UnityEvent();
        public ColorBlock colors;
        public bool interactable = true;
    }

    public class InputField : MonoBehaviour
    {
        public Text textComponent; public Graphic placeholder; public string text;
    }

    public class Canvas : MonoBehaviour
    {
        public RenderMode renderMode;
    }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }

    public class CanvasScaler : MonoBehaviour
    {
        public enum ScaleMode { ScaleWithScreenSize, ConstantPixelSize }
        public ScaleMode uiScaleMode;
        public Vector2 referenceResolution;
        public float matchWidthOrHeight;
    }

    public class GraphicRaycaster : MonoBehaviour { }
    public class Mask : MonoBehaviour { public bool showMaskGraphic; }

    public class ScrollRect : MonoBehaviour
    {
        public enum MovementType { Clamped, Elastic }
        public RectTransform content, viewport;
        public bool horizontal, vertical;
        public MovementType movementType;
    }

    public class VerticalLayoutGroup : MonoBehaviour
    {
        public float spacing;
        public RectOffset padding;
        public bool childForceExpandWidth, childForceExpandHeight;
    }

    public class ContentSizeFitter : MonoBehaviour
    {
        public enum FitMode { Unconstrained, PreferredSize }
        public FitMode verticalFit, horizontalFit;
    }

    public class LayoutElement : MonoBehaviour
    {
        public float preferredHeight, minHeight;
    }
}

namespace UnityEditor
{
    using UnityEngine;

    public enum BuildTargetGroup { iOS, Android, Standalone }
    public enum BuildTarget { iOS, Android, StandaloneOSX }
    public enum UIOrientation { LandscapeLeft, LandscapeRight, Portrait }

    [AttributeUsage(AttributeTargets.Method)]
    public class MenuItemAttribute : Attribute
    {
        public MenuItemAttribute(string itemName) { }
    }

    public static class PlayerSettings
    {
        public static string companyName, productName, bundleVersion;
        public static UIOrientation defaultInterfaceOrientation;
        public static bool allowedAutorotateToPortrait, allowedAutorotateToPortraitUpsideDown;
        public static bool allowedAutorotateToLandscapeLeft, allowedAutorotateToLandscapeRight;
        public static void SetApplicationIdentifier(BuildTargetGroup group, string identifier) { }
        public static class iOS
        {
            public static string buildNumber, targetOSVersionString, appleDeveloperTeamID;
            public static bool appleEnableAutomaticSigning;
        }
    }

    public static class AssetDatabase { public static void SaveAssets() { } }

    public class EditorBuildSettingsScene
    {
        public EditorBuildSettingsScene(string path, bool enabled) { }
    }
    public static class EditorBuildSettings
    {
        public static EditorBuildSettingsScene[] scenes;
    }

    public static class EditorUserBuildSettings
    {
        public static bool SwitchActiveBuildTarget(BuildTargetGroup group, BuildTarget target) { return true; }
    }

    public static class EditorApplication
    {
        public static void Exit(int code) { }
    }

    [Flags]
    public enum BuildOptions { None = 0 }

    public struct BuildPlayerOptions
    {
        public string[] scenes;
        public string locationPathName;
        public BuildTarget target;
        public BuildTargetGroup targetGroup;
        public BuildOptions options;
    }

    public static class BuildPipeline
    {
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options)
        { return new Build.Reporting.BuildReport(); }
    }

    namespace SceneManagement
    {
        public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
        public enum NewSceneMode { Single, Additive }
        public class Scene { }
        public static class EditorSceneManager
        {
            public static Scene NewScene(NewSceneSetup setup, NewSceneMode mode) { return new Scene(); }
            public static bool SaveScene(Scene scene, string path) { return true; }
        }
    }

    namespace Build
    {
        public interface IPostprocessBuildWithReport
        {
            int callbackOrder { get; }
            void OnPostprocessBuild(Reporting.BuildReport report);
        }

        namespace Reporting
        {
            public enum BuildResult { Succeeded, Failed }
            public struct BuildSummary
            {
                public BuildResult result;
                public BuildTarget platform;
                public string outputPath;
            }
            public class BuildReport
            {
                public BuildSummary summary;
            }
        }
    }

    namespace iOS.Xcode
    {
        public class PBXProject
        {
            public static string GetPBXProjectPath(string buildPath) { return buildPath; }
            public void ReadFromFile(string path) { }
            public void WriteToFile(string path) { }
            public string GetUnityMainTargetGuid() { return ""; }
            public string GetUnityFrameworkTargetGuid() { return ""; }
            public void SetBuildProperty(string targetGuid, string name, string value) { }
        }
    }
}
