namespace HistoryGen.Package.Format;

/// <summary>Questions that most games ask a world, as SQL. The tests run each of them.</summary>
public static class Recipes
{
    public static IReadOnlyList<(string Question, string Sql)> All { get; } =
    [
        ("Which realms live, and who rules them?", """
            SELECT r.entity_id, r.name_slots, p.position_key, f.figure_id, f.name_slots
            FROM entity r
            JOIN position_held p ON p.entity_id = r.entity_id AND p.end_year IS NULL
                AND p.position_key IN ('position.monarch', 'position.hold_lord', 'position.warden', 'position.warchief')
            JOIN figure f ON f.figure_id = p.figure_id
            WHERE r.type = 'entity.civilization' AND r.ended_event_id IS NULL;
            """),
        ("What lies near the cell 60, 60?", """
            SELECT site_id, type, state, name_slots, owner_entity_id, cell_x - 60 AS east, cell_y - 60 AS south
            FROM site
            ORDER BY (cell_x - 60) * (cell_x - 60) + (cell_y - 60) * (cell_y - 60)
            LIMIT 5;
            """),
        ("What do the people of a site do for a living?", """
            SELECT occupation_key, workers FROM site_occupation WHERE site_id = 1 ORDER BY workers DESC;
            """),
        ("Whose land is the cell 60, 60?", """
            SELECT entity_id FROM territory_run WHERE cell_y = 60 AND 60 BETWEEN x0 AND x1;
            """),
        ("Which realms hate each other most, and who are they?", """
            SELECT n.standing, n.since_year, a.name_slots, b.name_slots
            FROM entity_relation n
            JOIN entity a ON a.entity_id = n.a_entity_id
            JOIN entity b ON b.entity_id = n.b_entity_id
            ORDER BY n.standing
            LIMIT 5;
            """),
        ("What do two realms have against each other?", """
            SELECT e.event_id, e.year, e.type
            FROM event e
            JOIN event_participant a ON a.event_id = e.event_id AND a.kind = 'entity' AND a.ref_id = 1
            JOIN event_participant b ON b.event_id = e.event_id AND b.kind = 'entity' AND b.ref_id = 2
            WHERE e.importance >= 40
            ORDER BY e.event_id DESC;
            """),
        ("Which god does each realm pray to?", """
            SELECT r.entity_id, faith.name_slots, god.name_slots, json_extract(god.values_json, '$.domain')
            FROM entity r
            JOIN realm_faith now ON now.entity_id = r.entity_id
                AND now.year = (SELECT MAX(year) FROM realm_faith WHERE entity_id = r.entity_id)
            JOIN entity faith ON faith.entity_id = now.faith_entity_id
            JOIN json_each(faith.values_json, '$.gods') g
            JOIN entity god ON god.entity_id = g.value
            WHERE r.ended_event_id IS NULL;
            """),
        ("Why did an event happen? All that led to it, back to the first cause:", """
            WITH RECURSIVE why(event_id) AS (
                SELECT MAX(event_id) FROM event WHERE type = 'event.war_declared'
                UNION
                SELECT c.cause_event_id FROM event_cause c JOIN why USING (event_id))
            SELECT e.year, e.month, e.type FROM why JOIN event e USING (event_id) ORDER BY e.event_id;
            """),
        ("Which relics are free to find, in a ruin, in a lair or lost in the wild?", """
            SELECT a.artifact_id, a.type, a.name_slots, a.last_cell_x, a.last_cell_y, s.site_id, s.type
            FROM artifact a
            LEFT JOIN site s ON a.holder_kind = 'site' AND s.site_id = a.holder_id
            WHERE a.holder_kind IS NULL OR s.owner_entity_id IS NULL AND s.site_id IS NOT NULL;
            """),
    ];
}
