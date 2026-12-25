using ResulTus;
using ResulTus.Extensions;

// The analyzer package must be loaded by NuGet, not by a project reference or a
// direct Analyzer item. RESULT001 is deliberately compiled with warnings as errors.
Result<int> result = Result<int>.Success(42);
result.Map(value => value + 1);
