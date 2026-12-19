using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Mkw100Editor.Tests
{
    /// <summary>
    /// A small test runner, so that the project needs no packages. Runs every public static method
    /// without parameters in the classes whose name ends with "Tests".
    /// With "--screenshots folder" it also saves pictures of the window.
    /// </summary>
    internal static class Program
    {
        public static string ScreenshotFolder;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--screenshots") ScreenshotFolder = Directory.CreateDirectory(args[1]).FullName;

            int failed = 0, passed = 0;
            foreach (MethodInfo test in FindTests())
            {
                string name = test.DeclaringType.Name + "." + test.Name;
                try
                {
                    test.Invoke(null, null);
                    passed++;
                    Console.WriteLine("ok    " + name);
                }
                catch (TargetInvocationException error)
                {
                    failed++;
                    Console.WriteLine("FAIL  " + name);
                    Console.WriteLine("      " + error.InnerException);
                }
            }
            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        private static IEnumerable<MethodInfo> FindTests()
        {
            return typeof(Program).Assembly.GetTypes()
                .Where(type => type.Name.EndsWith("Tests", StringComparison.Ordinal))
                .OrderBy(type => type.Name)
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                .Where(method => method.GetParameters().Length == 0);
        }
    }

    internal static class Check
    {
        public static void True(bool condition, string what)
        {
            if (!condition) throw new Exception("Expected: " + what);
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception(what + ": expected " + expected + ", got " + actual);
        }

        public static T Throws<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T error)
            {
                return error;
            }
            throw new Exception("Expected " + typeof(T).Name);
        }
    }

    /// <summary>A folder that disappears after the test.</summary>
    internal sealed class TemporaryFolder : IDisposable
    {
        public readonly string Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mkw100-test-" + Guid.NewGuid().ToString("N"));

        public TemporaryFolder() { Directory.CreateDirectory(Path); }
        public void Dispose() { Directory.Delete(Path, true); }
    }
}
