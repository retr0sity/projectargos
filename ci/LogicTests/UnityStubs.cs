// Just enough of Unity to compile the game logic. Not part of the game.
using System;

namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object target) { }
        public static void DontDestroyOnLoad(Object target) { }
        public static T FindObjectOfType<T>() where T : class => null;
    }

    public class GameObject : Object
    {
        public GameObject(string name = "") { }
        public T AddComponent<T>() where T : MonoBehaviour, new() => new T { gameObject = this }.WakeUp<T>();
    }

    public class MonoBehaviour : Object
    {
        public GameObject gameObject;

        /// <summary>Calls Awake, as Unity does when an object appears in a scene.</summary>
        public T WakeUp<T>() where T : MonoBehaviour
        {
            typeof(T).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(this, null);
            return (T)this;
        }
    }

    public class ScriptableObject : Object { }

    public static class Debug { public static void Log(object message) { } }

    public static class Mathf
    {
        public static float Clamp(float value, float min, float max) => Math.Clamp(value, min, max);
        public static float Max(float a, float b) => Math.Max(a, b);
    }

    public class HeaderAttribute : Attribute { public HeaderAttribute(string text) { } }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string text) { } }
    public class TextAreaAttribute : Attribute { public TextAreaAttribute(int min, int max) { } }
    public class HideInInspector : Attribute { }
    public class SerializeField : Attribute { }
    public class CreateAssetMenuAttribute : Attribute { public string fileName, menuName; }
}

namespace TMPro { }

public static class MoodFloatingText
{
    public static string Last;
    public static void ShowIfPresent(string message) => Last = message;
}
