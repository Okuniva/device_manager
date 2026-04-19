using EmulatorManager.Models;
using EmulatorManager.Services.iOS;
using FluentAssertions;

namespace EmulatorManager.Tests;

/// <summary>
/// Tests for SimulatorFavoritesFilter.GetOfflineFavorites — the pure function
/// that determines which simulators to show as offline favorites on the main page.
/// </summary>
public class OfflineFavoriteSimulatorsFilterTests
{
    private static SimulatorDeviceInfo Sim(
        string udid, string name,
        EmulatorState state = EmulatorState.Offline) =>
        new(udid, name, "com.apple.CoreSimulator.SimDeviceType.iPhone-15",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2", state, state.ToString());

    private static IReadOnlyDictionary<string, IReadOnlySet<string>> Favs(string version, params string[] names) =>
        new Dictionary<string, IReadOnlySet<string>>
        {
            [version] = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase)
        };

    // ── basic matching ────────────────────────────────────────────────────────

    [Fact]
    public void GetOfflineFavorites_MatchByVersionAndName_ReturnsSimulator()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15") };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("17.2", "iPhone 15"), onlineUdids: new HashSet<string>());

        result.Should().ContainSingle().Which.Name.Should().Be("iPhone 15");
    }

    [Fact]
    public void GetOfflineFavorites_WrongVersion_ExcludesSimulator()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15") };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("16.0", "iPhone 15"), onlineUdids: new HashSet<string>());

        result.Should().BeEmpty("version key does not match");
    }

    [Fact]
    public void GetOfflineFavorites_NameMatchIsCaseInsensitive()
    {
        var sims = new[] { Sim("UDID-1", "iphone 15") };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("17.2", "iPhone 15"), onlineUdids: new HashSet<string>());

        result.Should().ContainSingle();
    }

    // ── exclusions ────────────────────────────────────────────────────────────

    [Fact]
    public void GetOfflineFavorites_RunningSim_ExcludedEvenIfFavorite()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15", EmulatorState.Running) };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("17.2", "iPhone 15"), onlineUdids: new HashSet<string>());

        result.Should().BeEmpty("running simulators are already shown as online devices");
    }

    [Fact]
    public void GetOfflineFavorites_UdidInOnlineSet_Excluded()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15", EmulatorState.Offline) };
        var onlineUdids = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "UDID-1" };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("17.2", "iPhone 15"), onlineUdids);

        result.Should().BeEmpty("already represented as an online device");
    }

    [Fact]
    public void GetOfflineFavorites_NotInFavorites_Excluded()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15") };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(sims, Favs("17.2", "iPhone 99"), onlineUdids: new HashSet<string>());

        result.Should().BeEmpty();
    }

    // ── edge cases ────────────────────────────────────────────────────────────

    [Fact]
    public void GetOfflineFavorites_EmptyFavorites_ReturnsEmpty()
    {
        var sims = new[] { Sim("UDID-1", "iPhone 15") };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(
            sims, new Dictionary<string, IReadOnlySet<string>>(), new HashSet<string>());

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetOfflineFavorites_EmptySimulators_ReturnsEmpty()
    {
        var result = SimulatorFavoritesFilter.GetOfflineFavorites(
            [], Favs("17.2", "iPhone 15"), new HashSet<string>());

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetOfflineFavorites_SameNameDifferentRuntimes_OnlyMatchingVersionIncluded()
    {
        var sim1 = new SimulatorDeviceInfo("UDID-1", "iPhone 15", "type",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2", EmulatorState.Offline, "Shutdown");
        var sim2 = new SimulatorDeviceInfo("UDID-2", "iPhone 15", "type",
            "com.apple.CoreSimulator.SimRuntime.iOS-16-4", EmulatorState.Offline, "Shutdown");

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(
            [sim1, sim2], Favs("17.2", "iPhone 15"), onlineUdids: new HashSet<string>());

        result.Should().ContainSingle().Which.Udid.Should().Be("UDID-1",
            "only the simulator matching the favorited version is included");
    }

    [Fact]
    public void GetOfflineFavorites_SameNameBothVersionsFavorited_AllIncluded()
    {
        var sim1 = new SimulatorDeviceInfo("UDID-1", "iPhone 15", "type",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2", EmulatorState.Offline, "Shutdown");
        var sim2 = new SimulatorDeviceInfo("UDID-2", "iPhone 15", "type",
            "com.apple.CoreSimulator.SimRuntime.iOS-16-4", EmulatorState.Offline, "Shutdown");
        var favorites = new Dictionary<string, IReadOnlySet<string>>
        {
            ["17.2"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "iPhone 15" },
            ["16.4"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "iPhone 15" }
        };

        var result = SimulatorFavoritesFilter.GetOfflineFavorites([sim1, sim2], favorites, onlineUdids: new HashSet<string>());

        result.Should().HaveCount(2, "both simulators are favorited under their respective versions");
    }

    [Fact]
    public void GetOfflineFavorites_MixedList_ReturnsOnlyMatchingOfflineFavorites()
    {
        var running = Sim("UDID-R", "iPhone 15 Running", EmulatorState.Running);
        var offlineFav = Sim("UDID-F", "iPhone 15 Fav");
        var offlineNonFav = Sim("UDID-N", "iPhone 14");

        var result = SimulatorFavoritesFilter.GetOfflineFavorites(
            [running, offlineFav, offlineNonFav], Favs("17.2", "iPhone 15 Fav"), onlineUdids: new HashSet<string>());

        result.Should().ContainSingle().Which.Udid.Should().Be("UDID-F");
    }
}
