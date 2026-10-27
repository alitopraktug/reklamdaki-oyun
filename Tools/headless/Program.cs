using System;
public static class Program
{
    public static int Main(string[] args)
    {
        UnityEngine.Resources.Root = args[0];
        foreach (var name in args[1].Split(','))
        {
            var t = Type.GetType(name);
            t.GetMethod("Run").Invoke(null, null);
        }
        return UnityEditor.EditorApplication.ExitCode;
    }
}
