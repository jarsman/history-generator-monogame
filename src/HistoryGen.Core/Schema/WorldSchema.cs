namespace HistoryGen.Core.Schema;

public enum ColumnType { Integer, Text }

/// <param name="Since">The format that added it, such as "1.1", or null if it was there in 1.0.</param>
public sealed record Column(string Name, ColumnType Type, string? Since = null);

/// <param name="Since">The format that added it, such as "1.1", or null if it was there in 1.0.</param>
public sealed record Table(string Name, IReadOnlyList<Column> Columns, IReadOnlyList<string> PrimaryKey, string? Since = null)
{
    /// <summary>How many columns the table had in 1.0. Later ones come after them.</summary>
    public int OriginalColumns { get; } = Columns.Count(c => c.Since is null);
}

/// <summary>
/// The tables of world.histdb, format 0.16.0. The column order is also the order
/// used for the content hash, so changing it changes every world's hash.
/// </summary>
/// <remarks>
/// From 1.0 on a minor version may add tables, and columns at the end of a table. Mark a column as "name:text@1.1", and
/// give a table its "since". The content hash leaves them out, so a world keeps its hash, and in older worlds they are empty.
/// </remarks>
public static class WorldSchema
{
    public const string FormatVersion = "0.16.0";

    /// <summary>Every table, sorted by name. This is the order they are hashed and written in.</summary>
    public static IReadOnlyList<Table> Tables { get; } =
    [
        Define("artifact", "artifact_id",
            "artifact_id type:text materials_json:text quality creator_figure_id created_event_id " +
            "holder_kind:text holder_id last_cell_x last_cell_y name_slots:text"),
        Define("cell_resource", "cell_x cell_y resource_key",
            "cell_x cell_y resource_key:text abundance"),
        Define("cultivator", "figure_id",
            "figure_id state_key:text stage stage_key:text talent since_year master_figure_id cell_x cell_y " +
            "god_entity_id way_key:text school_entity_id canon_entity_id"),
        Define("dynasty", "dynasty_id",
            "dynasty_id entity_id founder_figure_id name_slots:text founded_year ended_year " +
            "founded_event_id"),
        Define("entity", "entity_id",
            "entity_id type:text race_key:text parent_entity_id name_slots:text values_json:text " +
            "founded_event_id ended_event_id capital_site_id"),
        Define("entity_relation", "a_entity_id b_entity_id",
            "a_entity_id b_entity_id standing since_year"),
        Define("event", "event_id",
            "event_id type:text era year month date_precision cell_x cell_y site_id params_json:text " +
            "collection_id importance"),
        Define("event_cause", "event_id cause_event_id",
            "event_id cause_event_id"),
        Define("event_collection", "collection_id",
            "collection_id type:text name_slots:text start_year end_year outcome_key:text"),
        Define("event_participant", "event_id role kind ref_id",
            "event_id role:text kind:text ref_id"),
        Define("figure", "figure_id",
            "figure_id race_key:text sex:text birth_year death_year death_event_id name_slots:text " +
            "traits_json:text home_site_id dynasty_id entity_id goal_key:text goal_ref_kind:text " +
            "goal_ref_id upbringing_key:text occupation_key:text"),
        Define("figure_link", "figure_id other_figure_id link_type",
            "figure_id other_figure_id link_type:text start_year end_year strength cause_event_id"),
        Define("forebear", "forebear_id",
            "forebear_id species_id sex:text name_slots:text created_event_id"),
        Define("holy_site", "faith_entity_id site_id",
            "faith_entity_id site_id reason_key:text since_year event_id"),
        Define("lang_word", "lang_key slot_key",
            "lang_key:text slot_key:text word:text"),
        Define("market", "entity_id good_key",
            "entity_id good_key:text supply demand price"),
        Define("position_held", "figure_id entity_id position_key start_year",
            "figure_id entity_id position_key:text start_year end_year"),
        Define("realm_custom", "entity_id facet",
            "entity_id facet:text custom_key:text"),
        Define("realm_economy", "entity_id year",
            "entity_id year treasury income expenses population"),
        Define("realm_faith", "entity_id year",
            "entity_id year faith_entity_id devotion favour"),
        Define("realm_occupation", "entity_id occupation_key",
            "entity_id occupation_key:text workers since_year end_year event_id"),
        Define("realm_tech", "entity_id tech_key",
            "entity_id tech_key:text year means_key:text event_id source_entity_id"),
        Define("region", "region_id",
            "region_id name_slots:text biome_id cell_count bounds_json:text"),
        Define("site", "site_id",
            "site_id owner_entity_id cell_x cell_y type:text state:text population_json:text " +
            "founded_event_id ruined_event_id layout_seed theme_key:text name_slots:text livelihood_key:text"),
        Define("site_occupation", "site_id occupation_key",
            "site_id occupation_key:text workers"),
        Define("site_output", "site_id good_key",
            "site_id good_key:text amount"),
        Define("site_snapshot", "site_id year",
            "site_id year population wealth owner_entity_id"),
        Define("species", "species_id",
            "species_id parent_species_id race_key:text name_slots:text shaper_entity_id region_id cell_x cell_y " +
            "biome_key:text change_key:text emerged_year emerged_event_id ended_year ended_event_id"),
        Define("story_seed", "story_seed_id",
            "story_seed_id type:text importance cause_event_id params_json:text era status:text " +
            "resolved_event_id resolved_year outcome_key:text"),
        Define("story_seed_party", "story_seed_id role kind ref_id",
            "story_seed_id role:text kind:text ref_id"),
        Define("territory_run", "cell_y x0",
            "entity_id cell_y x0 x1"),
        Define("trade_route", "trade_route_id",
            "trade_route_id from_entity_id to_entity_id from_site_id to_site_id good_key:text volume start_year " +
            "end_year opened_event_id closed_event_id"),
    ];

    public static IReadOnlyList<string> Indexes { get; } =
    [
        "CREATE INDEX idx_event_year ON event(year)",
        "CREATE INDEX idx_event_site ON event(site_id)",
        "CREATE INDEX idx_event_cell ON event(cell_x, cell_y)",
        "CREATE INDEX idx_participant_ref ON event_participant(kind, ref_id)",
        "CREATE INDEX idx_artifact_holder ON artifact(holder_kind, holder_id)",
        "CREATE INDEX idx_cell_resource_key ON cell_resource(resource_key)",
        "CREATE INDEX idx_territory_entity ON territory_run(entity_id)",
        "CREATE INDEX idx_figure_dynasty ON figure(dynasty_id)",
        "CREATE INDEX idx_site_owner ON site(owner_entity_id)",
        "CREATE INDEX idx_event_era ON event(era, importance)",
        "CREATE INDEX idx_event_collection ON event(collection_id)",
        "CREATE INDEX idx_figure_entity ON figure(entity_id)",
        "CREATE INDEX idx_story_seed_status ON story_seed(status)",
        "CREATE INDEX idx_trade_route_from ON trade_route(from_entity_id)",
        "CREATE INDEX idx_trade_route_to ON trade_route(to_entity_id)",
    ];

    public static string CreateTableSql(Table table)
    {
        var columns = table.Columns.Select(c => $"{c.Name} {(c.Type == ColumnType.Text ? "TEXT" : "INTEGER")}");
        return $"CREATE TABLE {table.Name} ({string.Join(", ", columns)}, PRIMARY KEY ({string.Join(", ", table.PrimaryKey)}))";
    }

    /// <summary>
    /// The table that a column points into, or null. The end of its name says so: "..._figure_id" is always the
    /// figure_id of a row in "figure", and "..._entity_id" the entity_id of one in "entity".
    /// </summary>
    public static Table? TargetOf(Table table, Column column) =>
        column.Type == ColumnType.Integer && OwnId(table) != column.Name
            ? Tables.FirstOrDefault(t => OwnId(t) is { } id && (column.Name == id || column.Name.EndsWith("_" + id, StringComparison.Ordinal)))
            : null;

    /// <summary>The column that numbers the things in a table, such as "figure_id" in "figure" and "collection_id" in "event_collection".</summary>
    private static string? OwnId(Table table) =>
        table.PrimaryKey is [var id] && ("_" + table.Name + "_id").EndsWith("_" + id, StringComparison.Ordinal) ? id : null;

    /// <summary>Columns are whole numbers unless marked ":text". Those that came later end with "@" and the format that added them.</summary>
    public static Table Define(string name, string primaryKey, string columns, string? since = null) =>
        new(name, [.. columns.Split(' ').Select(DefineColumn)], primaryKey.Split(' '), since);

    private static Column DefineColumn(string text)
    {
        string[] parts = text.Split('@');
        string? since = parts.Length > 1 ? parts[1] : null;
        return parts[0].EndsWith(":text", StringComparison.Ordinal)
            ? new Column(parts[0][..^5], ColumnType.Text, since)
            : new Column(parts[0], ColumnType.Integer, since);
    }
}
