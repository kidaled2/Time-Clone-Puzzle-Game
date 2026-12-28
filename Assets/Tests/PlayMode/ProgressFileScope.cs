using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;

namespace TemporalEcho.Tests
{
    /// <summary>
    /// Points the game's save file at an empty temporary one for the whole test run, so tests neither depend on nor
    /// change the progress of whoever plays in this editor.
    /// </summary>
    [SetUpFixture]
    public sealed class ProgressFileScope
    {
        internal static readonly string TestFile = Path.Combine(Path.GetTempPath(), "TemporalEcho-test-progress.json");

        [OneTimeSetUp]
        public void UseTestFile()
        {
            StartEmpty();
        }

        [OneTimeTearDown]
        public void UsePlayerFile()
        {
            DeleteTestFiles();
            Call("UseFile", new object[] { null });
        }

        internal static void StartEmpty()
        {
            DeleteTestFiles();
            Reload();
        }

        /// <summary>Forgets what is in memory, like closing and reopening the game.</summary>
        internal static void Reload()
        {
            Call("UseFile", TestFile);
        }

        internal static object Call(string method, params object[] arguments)
        {
            Type progress = Type.GetType("TimeClone.Level.GameProgress, Assembly-CSharp", true);
            foreach (MethodInfo candidate in progress.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                ParameterInfo[] parameters = candidate.GetParameters();
                if (candidate.Name == method && parameters.Length == arguments.Length
                    && (arguments.Length == 0 || arguments[0] == null || parameters[0].ParameterType.IsInstanceOfType(arguments[0])))
                {
                    return candidate.Invoke(null, arguments);
                }
            }

            throw new MissingMethodException("GameProgress", method);
        }

        private static void DeleteTestFiles()
        {
            foreach (string suffix in new[] { "", ".bak", ".tmp" })
            {
                File.Delete(TestFile + suffix);
            }
        }
    }
}
