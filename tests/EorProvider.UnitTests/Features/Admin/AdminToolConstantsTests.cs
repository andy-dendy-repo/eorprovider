using EorProvider.Api.Domain;
using EorProvider.Api.Features.Admin.ProviderServices;
using EorProvider.Api.Features.Admin.ProviderTerms;
using EorProvider.Api.Infrastructure.Database;

namespace EorProvider.UnitTests.Features.Admin;

/// <summary>The hand-written value lists in admin MCP tool descriptions (they must be constants) match their sources.</summary>
public sealed class AdminToolConstantsTests
{
    [Fact]
    public void ServiceSlugs_Always_MatchServiceSeedSlugsInDisplayOrder() =>
        ProviderServicesTool.ServiceSlugs.Split(", ").ShouldBe(ServiceSeed.All.OrderBy(r => r.SortOrder).Select(r => r.Slug));

    [Fact]
    public void KindNames_Always_MatchTermKindNamesInDeclarationOrder() =>
        ProviderTermsTool.KindNames.Split(", ").ShouldBe(Enum.GetNames<TermKind>());
}
