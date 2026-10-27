// Testlerin kullandığı birkaç Unity sınıfının küçük taklidi (yalnızca başsız test için).
using System;
using System.Collections.Generic;
using System.IO;
namespace UnityEngine
{
    public class Object { }
    public class Sprite : Object { }
    public class Texture2D : Object { }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); public static void LogWarning(object o) => Console.WriteLine("WARN " + o); }
    public static class Application { public static bool isBatchMode => true; }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Clamp(float v, float a, float b) => Math.Max(a, Math.Min(b, v));
        public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static float Sin(float v) => (float)Math.Sin(v);
        public static float Cos(float v) => (float)Math.Cos(v);
        public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-5f;
    }
    public static class Resources
    {
        public static string Root;
        public static T Load<T>(string path) where T : Object, new()
            => File.Exists(Path.Combine(Root, path + ".png")) ? new T() : null;
    }
    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> d = new Dictionary<string, object>();
        public static int GetInt(string k, int def = 0) => d.TryGetValue(k, out var v) ? (int)v : def;
        public static void SetInt(string k, int v) => d[k] = v;
        public static bool HasKey(string k) => d.ContainsKey(k);
        public static void DeleteKey(string k) => d.Remove(k);
        public static void Save() { }
    }
}
namespace UnityEditor
{
    public class MenuItem : Attribute { public MenuItem(string s) { } }
    public static class EditorApplication { public static int ExitCode; public static void Exit(int c) { ExitCode = c; } }
}
