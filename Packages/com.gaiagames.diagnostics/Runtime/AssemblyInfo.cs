using System.Runtime.CompilerServices;

// Only the types a project using the package needs are public: the HUD component, the targets asset, the section API
// and the timing tools. The test assemblies also reach the internal ones (for example the HUD's frame sampler).
[assembly: InternalsVisibleTo("GaiaGames.Diagnostics.Tests")]
[assembly: InternalsVisibleTo("GaiaGames.Diagnostics.Tests.PlayMode")]
