using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace SinkingShip.Core.Tests
{
    /// <summary>
    /// Marks a test, or every test of a class, that holds the sim to the Godot game's answers:
    /// it reads the reference's data (TestData.ReferenceRoot, the Godot game's data/ as it was
    /// exported, frozen) where every other test reads the game's own Data. Every data helper
    /// of TestData, and TestData.Root itself, answers so for the test running, its SetUp and
    /// its fixture's OneTimeSetUp and anything it starts on another thread: NUnit keeps which
    /// test is running for each, and nothing is set that a test run beside it could see.
    /// A test held to an answer of Godot's (a golden pasted from tools/godot_goldens, a ported
    /// test that pins a number of a ship as the Godot game had her) is marked, so a change the
    /// game makes to its own data never moves it.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
    public sealed class ReferenceAttribute : Attribute
    {
        private static readonly Dictionary<string, bool> Marked = new Dictionary<string, bool>();

        /// <summary>Whether the test NUnit is running now (or the fixture it is setting up) is marked.</summary>
        public static bool Holds(TestContext.TestAdapter test)
        {
            string? className = test.ClassName;
            if (className == null)
            {
                return false;
            }

            string key = className + "." + test.MethodName;
            lock (Marked)
            {
                if (!Marked.TryGetValue(key, out bool marked))
                {
                    marked = IsMarked(className, test.MethodName);
                    Marked.Add(key, marked);
                }

                return marked;
            }
        }

        private static bool IsMarked(string className, string? methodName)
        {
            Type? type = typeof(ReferenceAttribute).Assembly.GetType(className);
            if (type == null)
            {
                return false;
            }

            if (type.IsDefined(typeof(ReferenceAttribute), true))
            {
                return true;
            }

            if (methodName == null)
            {
                return false;
            }

            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (method.Name == methodName && method.IsDefined(typeof(ReferenceAttribute), true))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
