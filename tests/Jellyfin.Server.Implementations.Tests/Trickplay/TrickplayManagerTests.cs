using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations;
using Jellyfin.Server.Implementations.Tests.Item;
using Jellyfin.Server.Implementations.Trickplay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Jellyfin.Server.Implementations.Tests.Trickplay;

public sealed class TrickplayManagerTests : SqliteDbTestFixture
{
    [Fact]
    public void BuildKeyframeTimestampMap_MapsEachSlotToNearestKeyframe()
    {
        long[] keyframes = [3040, 14660, 34160];
        var map = TrickplayManager.BuildKeyframeTimestampMap(keyframes, 4, 10000);
        Assert.Equal(new long[] { 3040L, 14660L, 14660L, 34160L }, map);
    }

    [Fact]
    public void BuildKeyframeTimestampMap_HandlesEmptyInputs()
    {
        Assert.Empty(TrickplayManager.BuildKeyframeTimestampMap([], 5, 10000));
        Assert.Empty(TrickplayManager.BuildKeyframeTimestampMap([1000], 0, 10000));
        Assert.Empty(TrickplayManager.BuildKeyframeTimestampMap([1000], 5, 0));
    }

    [Fact]
    public void BuildKeyframeTimestampMap_ChoosesPreviousOnTie()
    {
        var map = TrickplayManager.BuildKeyframeTimestampMap([15000, 25000], 3, 10000);
        Assert.Equal(15000L, map[2]);
    }

    [Fact]
    public async Task DeleteTrickplayDataAsync_DisposesDbContext()
    {
        var contexts = new List<JellyfinDbContext>();
        var factory = new Mock<IDbContextFactory<JellyfinDbContext>>();
        factory.Setup(f => f.CreateDbContextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var context = CreateDbContext();
                contexts.Add(context);
                return context;
            });

        // Only the database context factory is used when deleting trick play data.
        var trickPlayManager = new TrickplayManager(
            NullLogger<TrickplayManager>.Instance,
            null!,
            null!,
            null!,
            null!,
            null!,
            factory.Object,
            null!,
            null!);

        await trickPlayManager.DeleteTrickplayDataAsync(Guid.NewGuid(), CancellationToken.None);

        var context = Assert.Single(contexts);
        Assert.Throws<ObjectDisposedException>(() => context.Model);
    }
}
