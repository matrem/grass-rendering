using System.Runtime.CompilerServices;

// Only the types a project using the package needs are public (CodingRules 1). The test assemblies also reach the
// internal ones: the Edit Mode tests (for example the BRG culling callback body, the scatter HUD section) and the Play
// Mode tests (for example the spike timings read by the benchmark).
[assembly: InternalsVisibleTo("GaiaGames.Scatter.Tests")]
[assembly: InternalsVisibleTo("GaiaGames.Scatter.Tests.PlayMode")]
