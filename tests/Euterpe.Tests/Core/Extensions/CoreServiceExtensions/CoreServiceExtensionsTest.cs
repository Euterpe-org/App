using Autofac;
using Euterpe.Core.Extensions;

namespace Euterpe.Tests.Core.Extensions;

[Category("CoreServiceExtensionsTests")]
[TestSubject(typeof(CoreServiceExtensions))]
public sealed partial class CoreServiceExtensionsTest
{
    [Test]
    [Arguments(GameId.MuseDash)]
    [Arguments(GameId.MuseDash2)]
    public async Task RegisterPerGameCoreServices_GameIdProvided_ResolvesThatGamesSavedConfigAndInfo(GameId gameId)
    {
        var builder = new ContainerBuilder();
        builder.RegisterAppCoreServices();
        builder.RegisterPerGameCoreServices(gameId);

        await using var container = builder.Build();
        var config = container.Resolve<Config>();
        var savedGame = gameId is GameId.MuseDash ? config.MuseDash : config.MuseDash2;

        using var _ = Assert.Multiple();
        await Assert.That(container.Resolve<GameConfig>()).IsSameReferenceAs(savedGame);
        await Assert.That(container.Resolve<GameInfo>()).IsSameReferenceAs(savedGame.Info);
    }
}
