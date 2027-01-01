using Xunit;

namespace SafePath.Tests.Shared.Unix;

[CollectionDefinition(nameof(DisableParallelizationDefinition), DisableParallelization = true)]
public class DisableParallelizationDefinition { }