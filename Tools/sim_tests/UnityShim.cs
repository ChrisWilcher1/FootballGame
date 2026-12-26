// The few Unity names the engine tests mention, so they compile without Unity. Nothing here is part of the game.
using System;
using System.Collections;
using System.Text.Json;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Builders;
using NUnit.Framework.Internal.Commands;

namespace UnityEngine
{
    /// <summary>Saves public fields as JSON, as Unity's JsonUtility does for the career save.</summary>
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Plain = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
        static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions(Plain) { WriteIndented = true };

        public static string ToJson(object o, bool pretty = false) => JsonSerializer.Serialize(o, o.GetType(), pretty ? Pretty : Plain);
        public static T FromJson<T>(string json) => JsonSerializer.Deserialize<T>(json, Plain);
    }

    public static class Mathf
    {
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
    }

    public static class Debug
    {
        public static void Log(object o) => Console.WriteLine(o);
    }
}

namespace UnityEngine.TestTools
{
    /// <summary>A test that yields between steps. Here the steps simply run one after another.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class UnityTestAttribute : NUnitAttribute, ISimpleTestBuilder, IWrapTestMethod, IImplyFixture
    {
        public TestMethod BuildFrom(IMethodInfo method, Test suite) =>
            new NUnitTestCaseBuilder().BuildTestMethod(method, suite, new TestCaseParameters { ExpectedResult = null });

        public TestCommand Wrap(TestCommand command) => new Steps(command);

        sealed class Steps : DelegatingTestCommand
        {
            public Steps(TestCommand inner) : base(inner) { }

            public override TestResult Execute(TestExecutionContext context)
            {
                var steps = (IEnumerator)Test.Method.Invoke(context.TestObject, null);
                while (steps.MoveNext()) { }
                context.CurrentResult.SetResult(ResultState.Success);
                return context.CurrentResult;
            }
        }
    }
}

namespace FootballGame.Game
{
    /// <summary>Lets LockstepTests.cs compile. The two tests that call these are left out here and run in Unity.</summary>
    public static class OnlineSession
    {
        public static string InviteText(string code, bool internet) => throw new NotSupportedException("Unity only");
        public static bool IsInternetCode(string code) => throw new NotSupportedException("Unity only");
        public static string Clean(string code) => throw new NotSupportedException("Unity only");
    }
}
