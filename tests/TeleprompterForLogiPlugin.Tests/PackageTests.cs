namespace Loupedeck.TeleprompterForLogiPlugin.Tests
{
    using System.Runtime.CompilerServices;
    using System.Text.RegularExpressions;
    using System.Xml.Linq;

    using Xunit;

    // Mistakes here stop the plugin loading without an error message, so nothing else would catch them.
    public class PackageTests
    {
        private static readonly String Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));
        private static readonly String Manifest = File.ReadAllText(Path.Combine(Root, "src", "package", "metadata", "LoupedeckPackage.yaml"));
        private static readonly XDocument Project = XDocument.Load(Path.Combine(Root, "src", "TeleprompterForLogiPlugin.csproj"));

        [Fact]
        public void NameMatchesTheProject() => Assert.Equal(ProjectValue("PluginShortName"), ManifestValue("name"));

        [Fact]
        public void PluginClassIsNamedAfterTheManifest() =>
            Assert.True(File.Exists(Path.Combine(Root, "src", $"{ManifestValue("name")}Plugin.cs")));

        [Fact]
        public void VersionMatchesTheProject()
        {
            Assert.Equal(ProjectValue("Version"), ManifestValue("version"));
            Assert.Equal($"{ProjectValue("Version")}.0", ProjectValue("AssemblyVersion"));
            Assert.Equal($"{ProjectValue("Version")}.0", ProjectValue("FileVersion"));
        }

        [Theory]
        [InlineData("pluginFolderWin")]
        [InlineData("pluginFolderMac")]
        public void PluginFolderIsTheBuildOutput(String key) => Assert.Equal("bin/", ManifestValue(key));

        // Logitech's Plugin Structure page says plugins built with .NET 10 need 6.4 or higher
        [Fact]
        public void AsksForAServiceThatRunsNet10()
        {
            Assert.Equal("net10.0", ProjectValue("TargetFramework"));
            Assert.True(Version.TryParse(ManifestValue("minimumLoupedeckVersion"), out var minimum) && minimum >= new Version(6, 4));
        }

        [Fact]
        public void HasAnIcon() => Assert.True(File.Exists(Path.Combine(Root, "src", "package", "metadata", "Icon256x256.png")));

        private static String ManifestValue(String key) =>
            Regex.Match(Manifest, $@"^{key}:[ \t]*(\S+)", RegexOptions.Multiline).Groups[1].Value;

        private static String ProjectValue(String name) => Project.Descendants(name).Single().Value;

        private static String SourceFolder([CallerFilePath] String path = "") => Path.GetDirectoryName(path);
    }
}
