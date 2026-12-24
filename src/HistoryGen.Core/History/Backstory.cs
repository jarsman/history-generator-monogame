using HistoryGen.Core.Definitions;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>
/// Gives a world its past: realms, ruins, wars, faiths, dynasties and relics.
/// It is written from rules and tables, not played out year by year. Every step
/// has its own random streams.
/// </summary>
public static class Backstory
{
    public static HistoryState Write(WorldMap map, HistoryDefinitions definitions)
    {
        var state = new HistoryState(map, definitions);
        var land = new LandFacts(map);
        RealmPlacement.PlaceRealms(state, land);
        RealmPlacement.GrowTerritories(state, land);
        var sites = new SitePlacement(state, land);
        sites.PlaceSitesOfLivingRealms();
        foreach (Realm realm in state.FallenRealms)
        {
            sites.PlaceSitesOfFallenRealm(realm);
        }
        sites.PlaceLairs();

        // Each step builds on what the ones before it wrote.
        Founding.DateRealms(state);
        Founding.FoundFaithsAndRealms(state);
        Beasts.Arrive(state);
        Falls.EndRealms(state);
        Wars.BetweenNeighbours(state);
        Falls.SpreadPlagues(state);
        Beasts.Raid(state);
        Founding.SplitFaiths(state);
        Dynasties.BuildAll(state);
        Relics.Make(state);
        Founding.TellSiteFoundings(state);
        Wars.TellReasons(state);
        Tensions.PlantStorySeeds(state);
        Tensions.SetRelations(state);
        return state;
    }
}
