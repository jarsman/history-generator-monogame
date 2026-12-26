using HistoryGen.Core.Schema;
using Microsoft.Data.Sqlite;

namespace HistoryGen.Package;

/// <summary>A rule that some rows of a world break.</summary>
/// <param name="Example">One of them, in short.</param>
public sealed record Contradiction(string Rule, int Rows, string Example)
{
    public override string ToString() => $"{Rule}: {Rows}, such as {Example}";
}

/// <summary>
/// Looks for contradictions in the history of a world: the dead who act, realms
/// without a town, references to nothing. A game reads the same tables, so each
/// rule is a query for the rows that break it.
/// </summary>
public static class WorldCheck
{
    /// <summary>What a column with an id points at: "table.column table.column", the second being the key.</summary>
    private static readonly string[] References =
    [
        "artifact.creator_figure_id figure.figure_id", "artifact.created_event_id event.event_id",
        "cultivator.figure_id figure.figure_id", "cultivator.master_id figure.figure_id", "cultivator.god_entity_id entity.entity_id",
        "cultivator.school_entity_id entity.entity_id", "cultivator.canon_entity_id entity.entity_id",
        "dynasty.entity_id entity.entity_id", "dynasty.founder_figure_id figure.figure_id", "dynasty.founded_event_id event.event_id",
        "entity.parent_entity_id entity.entity_id", "entity.founded_event_id event.event_id",
        "entity.ended_event_id event.event_id", "entity.capital_site_id site.site_id",
        "entity_relation.entity_a entity.entity_id", "entity_relation.entity_b entity.entity_id",
        "event.site_id site.site_id", "event.collection_id event_collection.collection_id",
        "event_cause.event_id event.event_id", "event_cause.cause_event_id event.event_id",
        "event_participant.event_id event.event_id",
        "figure.death_event_id event.event_id", "figure.home_site_id site.site_id",
        "figure.dynasty_id dynasty.dynasty_id", "figure.entity_id entity.entity_id",
        "figure_link.figure_id figure.figure_id", "figure_link.other_id figure.figure_id", "figure_link.cause_event_id event.event_id",
        "species.parent_species_id species.species_id", "species.shaper_entity_id entity.entity_id", "species.region_id region.region_id",
        "species.emerged_event_id event.event_id", "species.ended_event_id event.event_id",
        "forebear.species_id species.species_id", "forebear.created_event_id event.event_id",
        "holy_site.faith_id entity.entity_id", "holy_site.site_id site.site_id", "holy_site.event_id event.event_id",
        "market.entity_id entity.entity_id", "realm_custom.entity_id entity.entity_id",
        "position_held.figure_id figure.figure_id", "position_held.entity_id entity.entity_id",
        "realm_economy.entity_id entity.entity_id", "realm_faith.entity_id entity.entity_id", "realm_faith.faith_id entity.entity_id",
        "realm_tech.entity_id entity.entity_id", "realm_tech.event_id event.event_id", "realm_tech.source_entity_id entity.entity_id",
        "site.owner_entity_id entity.entity_id", "site.founded_event_id event.event_id", "site.ruined_event_id event.event_id",
        "site_output.site_id site.site_id", "site_snapshot.site_id site.site_id", "site_snapshot.owner entity.entity_id",
        "story_seed.cause_event_id event.event_id", "story_seed.resolved_event_id event.event_id",
        "story_seed_party.story_seed_id story_seed.story_seed_id",
        "territory_run.entity_id entity.entity_id",
        "trade_route.entity_from entity.entity_id", "trade_route.entity_to entity.entity_id",
        "trade_route.site_from site.site_id", "trade_route.site_to site.site_id",
        "trade_route.opened_event_id event.event_id", "trade_route.closed_event_id event.event_id",
    ];

    /// <summary>Pairs of columns with a kind and an id, which can point at any subject.</summary>
    private static readonly (string Table, string Kind, string Id)[] SubjectReferences =
    [
        ("event_participant", "kind", "ref_id"), ("story_seed_party", "kind", "ref_id"),
        ("artifact", "holder_kind", "holder_id"), ("figure", "goal_ref_kind", "goal_ref_id"),
    ];

    /// <summary>
    /// Views that make the rules short. A thing that is over may still be named by what
    /// follows from its end, such as the burial of a ruler: those events are not "late".
    /// The gods are older than the first faith that prays to them, and shaped the peoples before it.
    /// </summary>
    private const string Views = """
        CREATE TEMP VIEW realm AS
            SELECT entity_id, capital_site_id, ended_event_id FROM entity WHERE type = 'entity.civilization';
        CREATE TEMP VIEW named AS
            SELECT p.kind, p.ref_id, p.role, e.* FROM event_participant p JOIN event e USING (event_id);
        CREATE TEMP VIEW ending AS
            SELECT 'figure' AS kind, figure_id AS ref_id, death_event_id AS event_id FROM figure WHERE death_event_id IS NOT NULL
            UNION ALL SELECT 'entity', entity_id, ended_event_id FROM entity WHERE ended_event_id IS NOT NULL
            UNION ALL SELECT 'species', species_id, ended_event_id FROM species WHERE ended_event_id IS NOT NULL;
        CREATE TEMP VIEW beginning AS
            SELECT 'entity' AS kind, entity_id AS ref_id, founded_event_id AS event_id FROM entity WHERE founded_event_id IS NOT NULL
                AND NOT (type = 'entity.deity' AND founded_event_id IN (SELECT event_id FROM event WHERE type = 'event.religion_founded'))
            UNION ALL SELECT 'artifact', artifact_id, created_event_id FROM artifact
            UNION ALL SELECT 'species', species_id, emerged_event_id FROM species
            UNION ALL SELECT 'forebear', forebear_id, created_event_id FROM forebear;
        CREATE TEMP VIEW throne AS
            SELECT * FROM position_held
            WHERE position_key NOT IN ('position.marshal', 'position.high_priest', 'position.champion', 'position.steward', 'position.regent');
        CREATE TEMP VIEW open_party AS
            SELECT s.story_seed_id, s.type, p.role, p.kind, p.ref_id
            FROM story_seed s JOIN story_seed_party p USING (story_seed_id) WHERE s.status = 'seed_status.open';
        """;

    /// <summary>Each query gives one column: a few words about a row that breaks the rule.</summary>
    private static readonly (string Rule, string Query)[] Rules =
    [
        // Time.
        ("An effect comes before its cause", """
            SELECT c.type || ' causes ' || e.type || ' in ' || e.year
            FROM event_cause k JOIN event e USING (event_id) JOIN event c ON c.event_id = k.cause_event_id
            WHERE c.event_id >= e.event_id OR (c.year, c.month) > (e.year, e.month)
            """),
        ("Someone acts after their end", """
            SELECT n.kind || ' ' || n.ref_id || ' in ' || n.type || ' as ' || n.role || ' in ' || n.year
            FROM named n JOIN ending x USING (kind, ref_id) JOIN event e ON e.event_id = x.event_id
            WHERE (n.year, n.month) > (e.year, e.month)
                AND NOT EXISTS (SELECT 1 FROM event_cause k WHERE k.event_id = n.event_id AND k.cause_event_id = e.event_id)
                -- The victim of an old secret is spoken of, and does not act.
                AND NOT (n.role = 'victim' AND n.type IN ('event.secret_learned', 'event.secret_told', 'event.confessed', 'event.truth_told'))
            """),
        ("Something is there before it began", """
            SELECT n.kind || ' ' || n.ref_id || ' in ' || n.type || ' as ' || n.role || ' in ' || n.year
            FROM named n JOIN beginning x USING (kind, ref_id) JOIN event b ON b.event_id = x.event_id
            WHERE (n.year, n.month) < (b.year, b.month)
            """),
        ("Someone acts before their birth", """
            SELECT 'figure ' || f.figure_id || ' in ' || n.type || ' in ' || n.year
            FROM named n JOIN figure f ON n.kind = 'figure' AND n.ref_id = f.figure_id WHERE n.year < f.birth_year
            """),
        ("Something happens at a site before it was founded", """
            SELECT e.type || ' at site ' || s.site_id || ' in ' || e.year
            FROM event e JOIN site s USING (site_id) JOIN event b ON b.event_id = s.founded_event_id
            WHERE (e.year, e.month) < (b.year, b.month)
            """),
        ("Something ends before it starts", """
            SELECT 'position of figure ' || figure_id FROM position_held WHERE end_year < start_year
            UNION ALL SELECT 'link of figure ' || figure_id FROM figure_link WHERE end_year < start_year
            UNION ALL SELECT 'collection ' || collection_id FROM event_collection WHERE end_year < start_year
            UNION ALL SELECT 'dynasty ' || dynasty_id FROM dynasty WHERE ended_year < founded_year
            UNION ALL SELECT 'trade route ' || trade_route_id FROM trade_route WHERE end_year < start_year
            """),
        ("An event lies outside the years of its war", """
            SELECT e.type || ' in ' || e.year || ', war ' || collection_id
            FROM event e JOIN event_collection c USING (collection_id) WHERE e.year < c.start_year OR e.year > c.end_year
            """),

        ("A war of the backstory has no cause", """
            SELECT 'event ' || event_id || ' in ' || year FROM event e WHERE type = 'event.war_declared' AND era = 0
                AND NOT EXISTS (SELECT 1 FROM event_cause k WHERE k.event_id = e.event_id)
            """),

        // Origins.
        ("The peoples do not come from one pair", """
            SELECT 'first species: ' || roots || ', forebears: ' || pair FROM (
                SELECT (SELECT COUNT(*) FROM species WHERE parent_species_id IS NULL) AS roots, (SELECT COUNT(*) FROM forebear JOIN species USING (species_id) WHERE race_id IS NULL) AS pair)
            WHERE roots <> 1 OR pair <> 2
            """),
        ("A realm is of a people without an origin", """
            SELECT 'entity ' || entity_id FROM entity e WHERE type = 'entity.civilization'
                AND (SELECT COUNT(*) FROM species s WHERE s.race_id = e.race_id AND s.ended_year IS NULL) <> 1
            """),
        ("A species does not live at the time its child splits off", """
            SELECT 'species ' || c.species_id FROM species c JOIN species p ON p.species_id = c.parent_species_id
            WHERE c.emerged_year <= p.emerged_year OR c.emerged_year > p.ended_year
            """),
        ("Only the peoples of today are still there", """
            SELECT 'species ' || species_id FROM species WHERE (race_id IS NULL) <> (ended_year IS NOT NULL)
            """),

        // Lives.
        ("The death of a figure does not match its event", """
            SELECT 'figure ' || figure_id FROM figure LEFT JOIN event e ON e.event_id = death_event_id
            WHERE death_year IS NOT e.year OR death_year < birth_year
            """),
        ("A child is younger or older than its parent allows", """
            SELECT 'figure ' || c.figure_id || ', child of ' || p.figure_id
            FROM figure_link l JOIN figure p USING (figure_id) JOIN figure c ON c.figure_id = l.other_id
            WHERE l.link_type = 'link.child' AND (c.birth_year < p.birth_year + 10 OR c.birth_year > p.death_year + 1)
            """),
        ("The dead are still married, friends or rivals", """
            SELECT l.link_type || ' of figures ' || a.figure_id || ' and ' || b.figure_id
            FROM figure_link l JOIN figure a USING (figure_id) JOIN figure b ON b.figure_id = l.other_id
            WHERE l.end_year IS NULL AND l.link_type IN ('link.spouse', 'link.friend', 'link.rival')
                AND (a.death_year IS NOT NULL OR b.death_year IS NOT NULL)
            """),
        ("The dead hold an office", """
            SELECT p.position_key || ' of figure ' || figure_id FROM position_held p JOIN figure f USING (figure_id)
            WHERE f.death_year IS NOT NULL AND (p.end_year IS NULL OR p.end_year > f.death_year)
            """),
        ("Someone of a living realm has a ruin for a home", """
            SELECT 'figure ' || f.figure_id FROM figure f JOIN site s ON s.site_id = f.home_site_id JOIN realm r USING (entity_id)
            WHERE f.death_year IS NULL AND r.ended_event_id IS NULL AND s.state = 'state.ruined'
            """),

        ("A rebel gets an office from the ruler they fight", """
            SELECT 'figure ' || n.ref_id || ' in ' || n.year FROM named n
                JOIN event_participant c ON c.event_id = n.event_id AND c.role = 'civ'
                JOIN named r ON r.type = 'event.rebellion' AND r.role = 'figure' AND r.kind = 'figure' AND r.ref_id = n.ref_id AND r.event_id < n.event_id
                JOIN event_participant o ON o.event_id = r.event_id AND o.role = 'civ' AND o.ref_id = c.ref_id
            WHERE n.type = 'event.appointed' AND n.role = 'figure' AND n.kind = 'figure'
                AND NOT EXISTS (SELECT 1 FROM named z WHERE z.role = 'civ' AND z.ref_id = c.ref_id AND z.event_id > r.event_id AND z.event_id < n.event_id
                    AND z.type IN ('event.rebellion_crushed', 'event.deposed', 'event.usurpation'))
            """),

        ("An office has two holders at once", """
            SELECT a.position_key || ' of entity ' || a.entity_id || ', figures ' || a.figure_id || ' and ' || b.figure_id
            FROM position_held a JOIN position_held b USING (entity_id, position_key)
            WHERE a.figure_id < b.figure_id AND a.start_year < coalesce(b.end_year, 1e9) AND b.start_year < coalesce(a.end_year, 1e9)
            """),
        ("Someone serves two realms at once", """
            SELECT 'figure ' || figure_id || ', ' || a.position_key || ' and ' || b.position_key
            FROM position_held a JOIN position_held b USING (figure_id)
            WHERE a.entity_id < b.entity_id AND a.start_year < coalesce(b.end_year, 1e9) AND b.start_year < coalesce(a.end_year, 1e9)
            """),
        ("Someone without hands leads an army or fights for a realm", """
            SELECT 'figure ' || a.ref_id || ' in ' || a.year FROM named a
                JOIN named l ON l.type = 'event.law_enforced' AND l.role = 'figure' AND l.ref_id = a.ref_id AND l.event_id < a.event_id
            WHERE a.type = 'event.appointed' AND a.role = 'figure' AND json_extract(l.params_json, '$.variant') = 'last_hand'
                AND json_extract(a.params_json, '$.position_key') IN ('position.marshal', 'position.champion')
            """),
        // No people is grown at ten.
        ("A small child rules, kills or makes a discovery", """
            SELECT 'figure ' || n.ref_id || ' in ' || n.type || ' in ' || n.year FROM named n JOIN figure f ON n.kind = 'figure' AND f.figure_id = n.ref_id
            WHERE n.year < f.birth_year + 10 AND (n.role, n.type) IN (VALUES
                ('ruler', 'event.appointed'), ('ruler', 'event.dismissed'), ('ruler', 'event.taxes_raised'), ('ruler', 'event.works_built'),
                ('ruler', 'event.martyred'), ('ruler', 'event.law_enforced'), ('ruler', 'event.law_pardoned'), ('ruler', 'event.rite_defied'),
                ('figure', 'event.rite_banned'), ('figure', 'event.tech_discovered'), ('figure', 'event.murder_failed'), ('murderer', 'event.murdered'))
            """),
        ("An exile finds refuge with the realm that cast them out", """
            SELECT 'figure ' || f.ref_id || ' in ' || f.year FROM named f JOIN event_participant t ON t.event_id = f.event_id AND t.role = 'civ'
                JOIN named x ON x.type = 'event.exiled' AND x.role = 'figure' AND x.ref_id = f.ref_id AND x.event_id < f.event_id
                JOIN event_participant o ON o.event_id = x.event_id AND o.role = 'civ' AND o.ref_id = t.ref_id
            WHERE f.type = 'event.fled_to' AND f.role = 'figure'
                AND NOT EXISTS (SELECT 1 FROM named z WHERE z.kind = 'figure' AND z.ref_id = f.ref_id AND z.event_id > x.event_id AND z.event_id < f.event_id
                    AND z.type IN ('event.vow_kept', 'event.name_cleared', 'event.seized_throne', 'event.succeeded', 'event.dynasty_founded', 'event.defected'))
            """),

        // Realms.
        ("A living realm has no seat of its own", """
            SELECT 'entity ' || r.entity_id FROM realm r JOIN site s ON s.site_id = r.capital_site_id
            WHERE r.ended_event_id IS NULL AND s.owner_entity_id IS NOT r.entity_id
            """),
        ("A living realm does not have exactly one ruler", """
            SELECT 'entity ' || entity_id FROM realm r WHERE r.ended_event_id IS NULL
                AND (SELECT COUNT(*) FROM throne t WHERE t.entity_id = r.entity_id AND t.end_year IS NULL) <> 1
            """),
        ("A fallen realm still has something", """
            SELECT what || ' of entity ' || entity_id FROM (
                SELECT 'site ' || site_id AS what, owner_entity_id AS entity_id FROM site
                UNION ALL SELECT 'land', entity_id FROM territory_run
                UNION ALL SELECT 'figure ' || figure_id, entity_id FROM figure WHERE death_year IS NULL
                UNION ALL SELECT position_key, entity_id FROM position_held WHERE end_year IS NULL
                UNION ALL SELECT 'dynasty ' || dynasty_id, entity_id FROM dynasty WHERE ended_year IS NULL
                UNION ALL SELECT 'artifact ' || artifact_id, holder_id FROM artifact WHERE holder_kind = 'entity'
                UNION ALL SELECT 'trade route ' || trade_route_id, entity_from FROM trade_route WHERE end_year IS NULL
                UNION ALL SELECT 'trade route ' || trade_route_id, entity_to FROM trade_route WHERE end_year IS NULL
            ) JOIN realm USING (entity_id) WHERE ended_event_id IS NOT NULL
            """),
        ("A ruin has an owner or people, or no event that ruined it", """
            SELECT 'site ' || site_id FROM site
            WHERE state = 'state.ruined' AND (owner_entity_id IS NOT NULL OR population_json <> '{}' OR ruined_event_id IS NULL)
                OR state <> 'state.ruined' AND ruined_event_id IS NOT NULL
            """),
        ("Trade goes on between sites that changed hands", """
            SELECT 'trade route ' || trade_route_id FROM trade_route t JOIN site a ON a.site_id = site_from JOIN site b ON b.site_id = site_to
            WHERE t.end_year IS NULL AND (a.owner_entity_id IS NOT t.entity_from OR b.owner_entity_id IS NOT t.entity_to)
            """),
        ("A number is below zero", """
            SELECT 'treasury of entity ' || entity_id FROM realm_economy WHERE treasury < 0
            UNION ALL SELECT 'people of site ' || site_id FROM site_snapshot WHERE population < 0 OR wealth < 0
            """),

        // Schools.
        ("Someone still belongs to a school that is no more", """
            SELECT 'figure ' || c.figure_id FROM cultivator c JOIN entity e ON e.entity_id = c.school_entity_id JOIN figure f USING (figure_id)
            WHERE e.ended_event_id IS NOT NULL AND c.state_key = 'cultivation.walking' AND f.death_year IS NULL
            """),
        ("A disciple does not go the way of the school", """
            SELECT 'figure ' || c.figure_id FROM cultivator c JOIN entity e ON e.entity_id = c.school_entity_id WHERE e.race_id <> c.way_key
            """),

        ("A lost book of ascension still has a reader", """
            SELECT 'figure ' || c.figure_id FROM cultivator c JOIN entity e ON e.entity_id = c.canon_entity_id JOIN figure f USING (figure_id)
            WHERE json_extract(e.values_json, '$.site') IS NOT NULL AND c.state_key = 'cultivation.walking' AND f.death_year IS NULL
            """),
        ("Someone reads a book of another way", """
            SELECT 'figure ' || c.figure_id FROM cultivator c JOIN entity e ON e.entity_id = c.canon_entity_id WHERE e.race_id <> c.way_key
            """),

        // Relics and story seeds.
        ("The dead hold an artifact", """
            SELECT 'artifact ' || artifact_id FROM artifact JOIN figure ON holder_kind = 'figure' AND holder_id = figure_id
            WHERE death_year IS NOT NULL
            """),
        ("An open story seed is about someone who is gone", """
            SELECT p.type || ', ' || p.role FROM open_party p JOIN ending x USING (kind, ref_id) WHERE p.role <> 'slain'
            """),
        ("An open story seed names the wrong holder", """
            SELECT h.type || ' ' || story_seed_id FROM open_party h JOIN open_party r USING (story_seed_id)
            LEFT JOIN artifact a ON r.kind = 'artifact' AND a.artifact_id = r.ref_id
            LEFT JOIN site s ON r.kind = 'site' AND s.site_id = r.ref_id
            WHERE h.role = 'holder' AND r.role <> 'holder' AND r.kind IN ('artifact', 'site')
                AND (h.kind, h.ref_id) IS NOT (coalesce(a.holder_kind, 'entity'), coalesce(a.holder_id, s.owner_entity_id))
            """),
        ("An open story seed names the wrong ruler", """
            SELECT h.type || ' ' || h.story_seed_id FROM open_party h JOIN open_party r USING (story_seed_id)
            WHERE h.role = 'ruler' AND r.role = 'civ' AND NOT EXISTS (
                SELECT 1 FROM throne t WHERE t.entity_id = r.ref_id AND t.figure_id = h.ref_id AND t.end_year IS NULL)
            """),
    ];

    /// <summary>Every rule that a world breaks. None, if it is sound.</summary>
    public static IReadOnlyList<Contradiction> Find(IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables)
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        WorldDatabase.Fill(db, tables);
        using (SqliteCommand views = db.CreateCommand())
        {
            views.CommandText = Views;
            views.ExecuteNonQuery();
        }
        var found = new List<Contradiction>();
        foreach ((string rule, string query) in Rules.Concat(ReferenceRules()))
        {
            using SqliteCommand command = db.CreateCommand();
            command.CommandText = query;
            using SqliteDataReader rows = command.ExecuteReader();
            int count = 0;
            string example = "";
            while (rows.Read())
            {
                example = count++ == 0 ? $"{rows.GetValue(0)}" : example;
            }
            if (count > 0)
            {
                found.Add(new Contradiction(rule, count, example));
            }
        }
        return found;
    }

    private static IEnumerable<(string Rule, string Query)> ReferenceRules()
    {
        foreach (string reference in References)
        {
            string[] parts = reference.Split(' ', '.');
            yield return ($"{parts[0]}.{parts[1]} points at nothing",
                $"SELECT {parts[1]} FROM {parts[0]} WHERE {parts[1]} NOT IN (SELECT {parts[3]} FROM {parts[2]})");
        }
        foreach ((string table, string kind, string id) in SubjectReferences)
        {
            yield return ($"{table}.{id} points at nothing", $"""
                SELECT {kind} || ' ' || {id} FROM {table} WHERE {kind} IS NOT NULL AND ({kind}, {id}) NOT IN (
                    SELECT 'entity', entity_id FROM entity UNION ALL SELECT 'site', site_id FROM site
                    UNION ALL SELECT 'figure', figure_id FROM figure UNION ALL SELECT 'dynasty', dynasty_id FROM dynasty
                    UNION ALL SELECT 'artifact', artifact_id FROM artifact UNION ALL SELECT 'collection', collection_id FROM event_collection
                    UNION ALL SELECT 'species', species_id FROM species UNION ALL SELECT 'forebear', forebear_id FROM forebear)
                """);
        }
    }
}
