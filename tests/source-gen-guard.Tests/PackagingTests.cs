using System.Xml.Linq;

namespace SourceGenGuard.Tests
{
    /// <summary>
    /// Verifies the package build assets from the repository sources. MSBuild itself is not run here.
    /// </summary>
    public sealed class PackagingTests
    {
        private const string _solutionFileName = "source-gen-guard.slnx";
        private const string _emitAttributesProperty = "SourceGenGuard_EmitAttributes";
        private const string _excludeAttributesDefine = "SOURCEGENGUARD_EXCLUDE_ATTRIBUTES";

        [Fact]
        public void Targets_DefinesExcludeAttributesWhenEmitAttributesIsFalse()
        {
            XDocument targets = LoadRepoXml("src", "source-gen-guard", "build", "SourceGenGuard.targets");

            XElement? group = targets.Root!.Elements("PropertyGroup")
                .FirstOrDefault(g => ((string?)g.Attribute("Condition") ?? string.Empty).Contains(_emitAttributesProperty));

            Assert.NotNull(group);
            string condition = (string)group!.Attribute("Condition")!;
            Assert.Contains(_emitAttributesProperty, condition);
            Assert.Contains(_excludeAttributesDefine, condition);
            Assert.Contains("'false'", condition);

            XElement? defineConstants = group.Element("DefineConstants");
            Assert.NotNull(defineConstants);
            Assert.Contains(_excludeAttributesDefine, defineConstants!.Value);
            Assert.Contains("$(DefineConstants)", defineConstants.Value);
        }

        [Fact]
        public void Csproj_PacksPropsAndTargetsToBuildAndBuildTransitive()
        {
            XDocument csproj = LoadRepoXml("src", "source-gen-guard", "source-gen-guard.csproj");

            var packed = csproj.Descendants("None")
                .Where(n => string.Equals((string?)n.Attribute("Pack"), "true", StringComparison.OrdinalIgnoreCase))
                .Select(n => ((string?)n.Attribute("Include"), (string?)n.Attribute("PackagePath")))
                .ToList();

            foreach (string file in new[] { "build/SourceGenGuard.props", "build/SourceGenGuard.targets" })
            {
                foreach (string packagePath in new[] { "build", "buildTransitive" })
                {
                    Assert.Contains((file, packagePath), packed);
                }
            }
        }

        private static XDocument LoadRepoXml(params string[] relativeSegments)
        {
            string path = Path.Combine(new[] { FindRepoRoot() }.Concat(relativeSegments).ToArray());
            Assert.True(File.Exists(path), $"Expected file was not found: {path}");
            return XDocument.Load(path);
        }

        private static string FindRepoRoot()
        {
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, _solutionFileName)))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }

            throw new DirectoryNotFoundException($"Could not locate {_solutionFileName} above {AppContext.BaseDirectory}.");
        }
    }
}
