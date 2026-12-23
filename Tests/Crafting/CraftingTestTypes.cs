using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static T FindAnyObjectByType<T>() where T : class => null;
        public static void Destroy(Object value) { }
        public static void DontDestroyOnLoad(Object value) { }
    }

    public class Transform
    {
        public Transform parent;
    }

    public class GameObject : Object
    {
        private readonly Dictionary<Type, object> components = new Dictionary<Type, object>();
        public Transform transform = new Transform();
        public GameObject() { }
        public GameObject(string value) { name = value; }
        public T AddComponent<T>() where T : new()
        {
            var inst = new T();
            if (inst is MonoBehaviour mb) mb.gameObject = this;
            components[typeof(T)] = inst;
            return inst;
        }
        public T GetComponent<T>() where T : class => components.TryGetValue(typeof(T), out var v) ? v as T : null;
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    public class MonoBehaviour : Object
    {
        public Transform transform = new Transform();
        public GameObject gameObject = new GameObject("test");
    }

    public static class Time
    {
        public static float timeScale = 1f;
        public static float unscaledTime;
    }

    public static class Mathf
    {
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
        public static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
        public static int CeilToInt(float value) => (int)Math.Ceiling(value);
    }

    public static class Resources
    {
        public static Object[] Assets = Array.Empty<Object>();
        public static T[] LoadAll<T>(string path) => Assets.OfType<T>().ToArray();
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; this.width = w; this.height = h; }
    }

    public enum TextureFormat { RGBA32 }

    public class Texture2D : Object
    {
        public int width = 64, height = 64;
        public Texture2D(int w, int h, TextureFormat fmt, bool mip) { }
        public bool LoadImage(byte[] data) => true;
    }

    public class Sprite : Object
    {
        public static Sprite Create(Texture2D tex, Rect rect, Vector2 pivot, float pixelsPerUnit = 100f) => new Sprite();
    }

    public static class Application
    {
        public static string dataPath = "Assets";
        public static bool isPlaying = true;
        public static bool runInBackground;
    }

    public static class Debug
    {
        public static void Log(object value, Object context = null) { }
        public static void LogWarning(object value, Object context = null) { }
        public static void LogError(object value, Object context = null) { }
        public static void LogException(Exception value, Object context = null) { }
    }

    public sealed class Header : Attribute { public Header(string value) { } }
    public sealed class Tooltip : Attribute { public Tooltip(string value) { } }
    public sealed class TextArea : Attribute { public TextArea(int min, int max) { } }
    public sealed class Min : Attribute { public Min(float value) { } }
    public sealed class ContextMenu : Attribute { public ContextMenu(string value) { } }
    public sealed class CreateAssetMenu : Attribute { public string fileName, menuName; public int order; }
    public sealed class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int order) { } }
    public sealed class DisallowMultipleComponent : Attribute { }
    public sealed class SerializeField : Attribute { }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethod : Attribute
    { public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType type) { } }
}

public class ResourceData : UnityEngine.ScriptableObject
{
    public string resourceID;
    public string resourceName;
    public string description;
    public UnityEngine.Sprite icon;
    public UnityEngine.Color resourceColor;
    public string hexColor = "#FFFFFF";
    public int baseValue = 5;
    public int maxStackSize = 999;
}

public static class WorldLaunch
{
    public static bool IsVisit;
}

public static class SaveSync
{
    public static bool SavesSuspended;
}

public class FoodAmountRecord
{
    public string resourceId;
    public long amount;
}

public class EconomySaveSystem
{
    public static EconomySaveSystem Instance;
    public EconomySaveData Progress = new EconomySaveData();
    public event Action PreparingSave;
    public void Attach(object target) { }
    public void MarkDirty() { }
    public bool SaveNow() { PreparingSave?.Invoke(); return true; }
}

namespace LumiWorld.Acs
{
    public static class ResourceInventoryUIPresentation
    {
        public static string LocalizeResourceName(string resourceId, string fallback) => fallback;
    }
}

