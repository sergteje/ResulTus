"""Dependency metadata must not be masked by a consumer referencing all packages."""
from pathlib import Path
import tempfile
import unittest
import zipfile

from pack import validate_dependencies


class DependencyManifestTests(unittest.TestCase):
    def test_dependency_is_required_per_framework(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            core = root / "Core.csproj"
            project = root / "Consumer.csproj"
            project.write_text("""
<Project><PropertyGroup><TargetFrameworks>net8.0;net9.0</TargetFrameworks></PropertyGroup>
<ItemGroup><ProjectReference Include="Core.csproj" />
<PackageReference Include="Example.Logging" />
<PackageReference Include="Microsoft.CodeAnalysis.CSharp" PrivateAssets="all" /></ItemGroup>
</Project>""")
            projects = {"ResulTus.Core": ("1.0.0", core)}
            package = root / "Consumer.nupkg"

            def write_nuspec(net9, leaked=""):
                with zipfile.ZipFile(package, "w") as archive:
                    dep = '<dependency id="ResulTus.Core" version="1.0.0" />'
                    logging = '<dependency id="Example.Logging" version="1.0.0" />'
                    archive.writestr("Consumer.nuspec", f"""
<package><metadata><dependencies>
<group targetFramework="net8.0">{dep}{logging}{leaked}</group>
<group targetFramework="net9.0">{logging}{net9}</group>
</dependencies></metadata></package>""")
                return dep

            dep = write_nuspec("")
            with self.assertRaisesRegex(ValueError, "net9.0.*missing nuspec dependencies"):
                validate_dependencies(project, package, projects)
            write_nuspec(dep)
            validate_dependencies(project, package, projects)
            write_nuspec(dep, '<dependency id="Microsoft.CodeAnalysis.CSharp" version="5.12.0" />')
            with self.assertRaisesRegex(ValueError, "private dependencies leaked"):
                validate_dependencies(project, package, projects)


if __name__ == "__main__":
    unittest.main()
