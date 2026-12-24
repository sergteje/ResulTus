// Copyright (c) ResulTus. All rights reserved.

using System.Text.RegularExpressions;

var root = FindRoot();
if (root is null)
{
    Console.Error.WriteLine("SkillGate must run inside the ResulTus repository (ResulTus.slnx not found).");
    return 2;
}

var errors = new List<string>();
var expected = ExpectedSkills();
var skills = ValidatePackages(root, expected, errors);
Console.Error.WriteLine($"skill gate: inspecting {expected.Count} package mappings, {skills.Count} skill(s)");
if (errors.Count == 0)
{
    Console.WriteLine($"skill gate: {expected.Count} packages, {skills.Count} skills valid");
    return 0;
}

foreach (var error in errors)
{
    Console.Error.WriteLine(error);
}

Console.Error.WriteLine($"skill gate: FAILED - {errors.Count} violation(s)");
return 1;

static string? FindRoot()
{
    for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "ResulTus.slnx")))
        {
            return directory.FullName;
        }
    }

    return null;
}

static Dictionary<string, string> ExpectedSkills() => new(StringComparer.Ordinal)
{
    ["ResulTus"] = "resultus",
    ["ResulTus.Extensions"] = "resultus-extensions",
    ["ResulTus.Collections"] = "resultus-collections",
    ["ResulTus.Serialization"] = "resultus-serialization",
    ["ResulTus.Validation"] = "resultus-validation",
    ["ResulTus.Validation.FluentValidation"] = "resultus-validation-fluentvalidation",
    ["ResulTus.Contracts"] = "resultus-contracts",
    ["ResulTus.Contracts.SourceGenerators"] = "resultus-contracts-source-generators",
    ["ResulTus.Contracts.Mediator"] = "resultus-contracts-mediator",
    ["ResulTus.AspNetCore"] = "resultus-aspnetcore",
    ["ResulTus.HttpClient"] = "resultus-httpclient",
    ["ResulTus.Logging"] = "resultus-logging",
    ["ResulTus.Diagnostics"] = "resultus-diagnostics",
    ["ResulTus.Testing"] = "resultus-testing",
    ["ResulTus.Mediator"] = "resultus-mediator",
    ["ResulTus.Mediator.SourceGenerators"] = "resultus-mediator-source-generators",
    ["ResulTus.Resilience"] = "resultus-resilience",
    ["ResulTus.Resilience.DependencyInjection"] = "resultus-resilience-dependencyinjection",
    ["ResulTus.Mapper"] = "resultus-mapper",
    ["ResulTus.Mapper.SourceGenerators"] = "resultus-mapper-source-generators",
    ["ResulTus.SourceGenerators"] = "resultus-source-generators",
    ["ResulTus.Analyzers"] = "resultus-analyzers",
    ["ResulTus.Workflow"] = "resultus-workflow",
    ["ResulTus.Union"] = "resultus-union",
    ["ResulTus.Union.SourceGenerators"] = "resultus-union-source-generators",
};

static List<string> ValidatePackages(string root, Dictionary<string, string> expected, List<string> errors)
{
    var src = Path.Combine(root, "src");
    var packages = Directory.EnumerateDirectories(src)
        .Select(Path.GetFileName)
        .Where(name => name is not null)
        .Cast<string>()
        .OrderBy(name => name, StringComparer.Ordinal)
        .ToArray();

    foreach (var package in packages)
    {
        if (!expected.ContainsKey(package))
        {
            errors.Add($"package '{package}' has no skill mapping; update scripts/SkillGate and the specification.");
        }
    }

    foreach (var package in expected.Keys.OrderBy(name => name, StringComparer.Ordinal))
    {
        if (!packages.Contains(package, StringComparer.Ordinal))
        {
            errors.Add($"expected package '{package}' is missing under src/.");
        }
    }

    var centralTargets = Path.Combine(root, "Directory.Build.targets");
    if (!File.Exists(centralTargets)
        || !File.ReadAllText(centralTargets).Contains("skills/**/*", StringComparison.Ordinal)
        || !File.ReadAllText(centralTargets).Contains("PackagePath=\"skills/%(RecursiveDir)%(Filename)%(Extension)\"", StringComparison.Ordinal))
    {
        errors.Add("Directory.Build.targets must pack skills/**/* to skills/%(RecursiveDir)%(Filename)%(Extension).");
    }

    foreach (var nonPackage in new[] { "tests", "samples" })
    {
        var directory = Path.Combine(root, nonPackage);
        if (!Directory.Exists(directory))
        {
            continue;
        }

        foreach (var stray in Directory.EnumerateDirectories(directory, "skills", SearchOption.AllDirectories))
        {
            errors.Add($"unexpected skills directory outside src/: {Path.GetRelativePath(root, stray)}.");
        }
    }

    var seenNames = new HashSet<string>(StringComparer.Ordinal);
    var skills = new List<string>();
    foreach (var (package, expectedSkill) in expected.OrderBy(pair => pair.Key, StringComparer.Ordinal))
    {
        var packageDir = Path.Combine(src, package);
        var skillsDir = Path.Combine(packageDir, "skills");
        if (!Directory.Exists(skillsDir))
        {
            errors.Add($"package '{package}' is missing skills/.");
            continue;
        }

        var folders = Directory.EnumerateDirectories(skillsDir)
            .Select(Path.GetFileName)
            .Where(name => name is not null)
            .Cast<string>()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        if (!folders.Contains(expectedSkill, StringComparer.Ordinal))
        {
            errors.Add($"package '{package}' is missing skills/{expectedSkill}/SKILL.md.");
        }

        foreach (var folder in folders)
        {
            var skillDir = Path.Combine(skillsDir, folder);
            var skillFile = Path.Combine(skillDir, "SKILL.md");
            if (!File.Exists(skillFile))
            {
                errors.Add($"package '{package}' skill folder '{folder}' is missing SKILL.md.");
                continue;
            }

            if (!Regex.IsMatch(folder, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            {
                errors.Add($"package '{package}' skill folder '{folder}' is not lowercase letters/numbers/hyphens.");
            }

            if (!seenNames.Add(folder))
            {
                errors.Add($"skill name '{folder}' is not unique across packages.");
            }

            if (folder != expectedSkill)
            {
                errors.Add($"package '{package}' skill folder '{folder}' does not match mapping '{expectedSkill}'.");
            }

            ValidateSkill(package, skillDir, skillFile, folder, errors);
            skills.Add(folder);
        }
    }

    return skills;
}

static void ValidateSkill(string package, string skillDir, string skillFile, string folder, List<string> errors)
{
    string relative = Path.GetRelativePath(Directory.GetCurrentDirectory(), skillFile);
    string[] lines = File.ReadAllLines(skillFile);
    if (lines.Length == 0 || lines[0].Trim() != "---")
    {
        errors.Add($"{relative}: missing YAML frontmatter opening delimiter.");
        return;
    }

    int close = Array.FindIndex(lines, 1, line => line.Trim() == "---");
    if (close < 0)
    {
        errors.Add($"{relative}: missing YAML frontmatter closing delimiter.");
        return;
    }

    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    string? section = null;
    for (int index = 1; index < close; index++)
    {
        string line = lines[index];
        if (string.IsNullOrWhiteSpace(line))
        {
            continue;
        }

        bool indented = char.IsWhiteSpace(line[0]);
        string trimmed = line.Trim();
        int colon = trimmed.IndexOf(':');
        if (colon <= 0)
        {
            errors.Add($"{relative}: malformed frontmatter line '{trimmed}'.");
            continue;
        }

        string key = trimmed[..colon].Trim();
        string value = trimmed[(colon + 1)..].Trim();
        if (indented && section is not null)
        {
            values[$"{section}.{key}"] = value;
        }
        else if (value.Length == 0)
        {
            section = key;
        }
        else
        {
            section = null;
            values[key] = value;
        }
    }

    foreach (var required in new[] { "name", "description", "license", "metadata.author", "metadata.version" })
    {
        if (!values.TryGetValue(required, out string? value) || string.IsNullOrWhiteSpace(Unquote(value)))
        {
            errors.Add($"{relative}: missing frontmatter '{required}'.");
        }
    }

    if (values.TryGetValue("name", out string? name) && Unquote(name) != folder)
    {
        errors.Add($"{relative}: frontmatter name '{Unquote(name)}' must match folder '{folder}'.");
    }

    if (values.TryGetValue("description", out string? description))
    {
        if (description.StartsWith('>') || description.StartsWith('|'))
        {
            errors.Add($"{relative}: description must be a single quoted line, not a block scalar.");
        }

        if (description.Length < 2 || !((description[0] == '"' && description[^1] == '"') || (description[0] == '\'' && description[^1] == '\'')))
        {
            errors.Add($"{relative}: description must be quoted on one line.");
        }

        string text = Unquote(description);
        if (!text.StartsWith("Trigger:", StringComparison.Ordinal))
        {
            errors.Add($"{relative}: description must start with 'Trigger:'.");
        }

        if (text.Length > 250)
        {
            errors.Add($"{relative}: description is {text.Length} characters; maximum is 250.");
        }
    }

    string body = string.Join('\n', lines[(close + 1)..]);
    string[] headings = lines[(close + 1)..]
        .Where(line => line.StartsWith("## ", StringComparison.Ordinal))
        .Select(line => line[3..].Trim())
        .ToArray();
    string[] requiredHeadings =
    [
        "Activation Contract", "Hard Rules", "Decision Gates", "Execution Steps", "Output Contract", "References",
    ];
    int lastIndex = -1;
    foreach (var heading in requiredHeadings)
    {
        int headingIndex = Array.IndexOf(headings, heading);
        if (headingIndex < 0)
        {
            errors.Add($"{relative}: missing section '## {heading}'.");
        }
        else if (headingIndex <= lastIndex)
        {
            errors.Add($"{relative}: section '## {heading}' is out of order.");
        }
        else
        {
            lastIndex = headingIndex;
        }
    }

    if (Regex.IsMatch(body, @"(?i)(github\.com/sergteje/ResulTus|blob/main|Directory\.Build|release\.yml|allowed-tools|Keywords:)")
        || Regex.IsMatch(body, @"(?:^|[^A-Za-z0-9])(?:src|docs|scripts|odd|tests|samples|\.github)/"))
    {
        errors.Add($"{relative}: contains a repository-internal path, workflow or unsupported key.");
    }

    foreach (Match link in Regex.Matches(body, @"\]\(([^)]+)\)"))
    {
        string target = link.Groups[1].Value.Trim();
        if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            || target.StartsWith('/')
            || target.StartsWith("..", StringComparison.Ordinal)
            || !File.Exists(Path.Combine(skillDir, target.Split('#')[0])))
        {
            errors.Add($"{relative}: link '{target}' must point to a file inside the skill folder.");
        }
    }

    if (body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length > 900)
    {
        errors.Add($"{relative}: body exceeds the 900-word hard budget.");
    }

    foreach (var file in Directory.EnumerateFiles(skillDir, "*", SearchOption.AllDirectories))
    {
        string fileName = Path.GetFileName(file);
        string extension = Path.GetExtension(file).ToLowerInvariant();
        if (!string.Equals(Path.GetFullPath(file), Path.GetFullPath(skillFile), StringComparison.OrdinalIgnoreCase)
            && extension is ".sh" or ".ps1" or ".psm1" or ".py" or ".js" or ".ts" or ".cs" or ".exe" or ".dll")
        {
            errors.Add($"{relative}: unexpected executable/script file '{Path.GetRelativePath(skillDir, file)}'.");
        }
    }
}

static string Unquote(string value)
    => value.Length >= 2
        && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\''))
        ? value[1..^1]
        : value;
