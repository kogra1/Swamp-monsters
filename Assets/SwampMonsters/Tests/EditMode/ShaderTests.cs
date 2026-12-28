using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace SwampMonsters.Tests
{
    public class ShaderTests
    {
        static readonly string[] AsPlayed = { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT", "_CLUSTER_LIGHT_LOOP" };

        /// <summary>Compiles every part from scratch, lamps and shadows on. Unity only mentions a warning the first time it builds one.</summary>
        [Test, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public void Shaders_compile_without_a_warning([Values("Toon", "Water", "Sky", "Flat", "Ink")] string name)
        {
            var shader = Resources.Load<Shader>("Shaders/" + name);
            Assert.NotNull(shader);
            var words = AsPlayed.Intersect(shader.keywordSpace.keywordNames).ToArray();
            var parts = ShaderUtil.GetShaderData(shader).GetSubshader(0);
            Assert.Greater(parts.PassCount, 0);
            for (int p = 0; p < parts.PassCount; p++)
                foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    var made = parts.GetPass(p).CompileVariant(stage, words, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                    var said = string.Join("\n", made.Messages.Select(m => $"{m.severity}: {m.message} ({m.file}, line {m.line})"));
                    Assert.IsTrue(made.Success, $"pass {p}, {stage}: {said}");
                    Assert.IsEmpty(said, $"pass {p}, {stage}");
                }
        }
    }
}
