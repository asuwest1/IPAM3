using IPAM3.Security;

namespace IPAM3.Tests;

/// <summary>Group names are resolved to SIDs through this cache.</summary>
public class LastKnownCacheTests
{
    private DateTime _now = new(2027, 1, 1);
    private string? _sid = "old";
    private int _lookups;
    private readonly LastKnownCache<string> _cache;

    public LastKnownCacheTests()
    {
        _cache = new LastKnownCache<string>(_ => { _lookups++; return _sid; }, () => _now);
    }

    [Fact]
    public void A_recreated_group_is_picked_up_after_a_few_minutes()
    {
        Assert.Equal("old", _cache.Get("g"));
        _sid = "new";
        Assert.Equal("old", _cache.Get("G"));
        Assert.Equal(1, _lookups);

        _now += LastKnownCache<string>.Lifetime;
        Assert.Equal("new", _cache.Get("g"));
    }

    [Fact]
    public void Refresh_picks_it_up_at_once()
    {
        _cache.Get("g");
        _sid = "new";
        Assert.Equal("new", _cache.Refresh("g"));
        Assert.Equal("new", _cache.Get("g"));
    }

    [Fact]
    public void An_outage_keeps_the_last_known_value_without_retrying_every_time()
    {
        _cache.Get("g");
        _sid = null;
        _now += LastKnownCache<string>.Lifetime;

        Assert.Equal("old", _cache.Get("g"));
        Assert.Equal("old", _cache.Get("g"));
        Assert.Equal(2, _lookups);
        Assert.Null(_cache.Refresh("g"));
        Assert.Null(_cache.Get("never seen"));
    }
}
