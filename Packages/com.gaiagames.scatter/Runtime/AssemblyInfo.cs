using System.Runtime.CompilerServices;

// Only the types a project using the package needs are public (CodingRules 1). The test assemblies also reach the
// internal ones: the Edit Mode tests (for example the BRG culling callback body) and the Play Mode tests (for example
// the frame sampler behind the debug HUD).
[assembly: InternalsVisibleTo("Scatter.Tests")]
[assembly: InternalsVisibleTo("Scatter.Tests.PlayMode")]
