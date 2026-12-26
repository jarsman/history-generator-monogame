namespace HistoryGen.Package.Format;

/// <summary>What every table and column of a world means, in words. The reference in docs/ is made from these.</summary>
/// <remarks>A table or column without a note, and a note without its column, fail the tests.</remarks>
public static class SchemaNotes
{
    // A table stands at the start of a line, its columns below it.
    private const string Text = """
        artifact: Relics and other famous things.
          artifact_id: The number of the artifact, from 1.
          type: What it is.
          materials_json: A list with the key of what it is made of.
          quality: How fine it is, 0 to 100.
          creator_figure_id: Who made it. Empty if it fell from heaven.
          created_event_id: How it came into the world.
          holder_kind: What has it now: a person, a realm (entity) or a site. Empty if it is lost.
          holder_id: The id of the holder, in the table that holder_kind names.
          last_cell_x: Where it was last seen, from the west.
          last_cell_y: Where it was last seen, from the north.
          name_slots: Its name.
        cell_resource: What lies in the ground. grid.bin only says that it is there; this says how much.
          cell_x: The cell, from the west.
          cell_y: The cell, from the north.
          resource_key: What it is, as in defs/resources.json.
          abundance: How many units lie there.
        cultivator: Everyone who walked the path of ascension.
          figure_id: Who it is.
          state_key: Whether they still walk it, went mad, died or became a god.
          stage: How far they came, 1 to 5.
          stage_key: The name of that stage.
          talent: 0 to 100.
          since_year: The year they set out.
          master_figure_id: Who taught them.
          cell_x: Their hermitage, from the west.
          cell_y: Their hermitage, from the north.
          god_entity_id: The god they became.
          way_key: How they want to ascend.
          school_entity_id: Their school, or the last one.
          canon_entity_id: The book they learn from.
        dynasty: Ruling houses.
          dynasty_id: The number of the house, from 1.
          entity_id: The realm it rules or ruled.
          founder_figure_id: Who founded it.
          name_slots: Its name.
          founded_year: The year it began.
          ended_year: The year it lost its throne. Empty if it still rules.
          founded_event_id: How it began. Empty for the first house of a realm, which began with the realm.
        entity: Groups and powers that act: realms, faiths, gods, bands of monsters, guilds, schools of ascension and their books.
          entity_id: The number of the entity, from 1.
          type: What kind of entity it is. entity.civilization is a realm and entity.canon a book of ascension.
          race_key: The people of a realm, faith or god. For a band the kind of monster, for a school or book its way, for a guild its occupation.
          parent_entity_id: The realm its people left, the faith it broke away from, the faith that prays to this god, or the school or book it comes from.
          name_slots: Its name.
          values_json: What is special about its type. A realm has what it holds dear, 0 to 100 each. A faith has "gods" (entity ids) and "piety". A god has "domain", and one who was mortal "mortal" (a figure), "replaced" (the god before) and "since" (a year). A band has "cell", "site" and "strength". A guild has "founder", "head" (its master) and "site". A school has "canon", "founder" and "head". A book has "author", "gift", "second" (another way) and "site" (where it lies, once nobody reads it).
          founded_event_id: How it began.
          ended_event_id: How it ended. Empty if it is still there.
          capital_site_id: The seat of a realm, also of a fallen one.
        entity_relation: What two living realms think of each other. Each pair is there once, with the lower id first.
          a_entity_id: One realm.
          b_entity_id: The other.
          standing: From -100, hatred, to 100, close friends.
          since_year: The year it last changed.
        event: Everything that happened, in the order of time.
          event_id: The number of the event. A higher id never happened earlier.
          type: What happened. See "Events".
          era: 0 is the backstory, 1 the chronicle, 2 the origins of the peoples.
          year: The year. 0 and below lie before the chronicle.
          month: 1 to 12, or 0 if nobody knows any more.
          date_precision: How well the date is known: 0 exactly, 1 to the decade, 2 to the century, 3 to the millennium. Round what you show to that.
          cell_x: Where it happened, from the west.
          cell_y: Where it happened, from the north.
          site_id: The site where it happened.
          params_json: The details, as a flat object. See "Events".
          collection_id: The war it belongs to.
          importance: 0 to 100. Below 40 is daily life; from 60 on, a realm remembers it.
        event_cause: What led to what. An event can have more than one cause.
          event_id: The event that came of it.
          cause_event_id: The event that led to it. It is never later.
        event_collection: Wars, with all that happened in them.
          collection_id: The number of the war, from 1.
          type: A war between realms or within one.
          name_slots: Its name.
          start_year: The year it began.
          end_year: The year it ended. For a war that still goes on, the last year.
          outcome_key: How it ended, or outcome.ongoing.
        event_participant: Who and what an event is about.
          event_id: The event.
          role: The part they play in it. It is also the name of the place in the sentence.
          kind: The table to look in: entity, figure, site, artifact, dynasty, species or forebear.
          ref_id: The id in that table.
        figure: People and great beasts, dead and alive.
          figure_id: The number of the figure, from 1.
          race_key: Their people, or what kind of beast it is.
          sex: The sex. Beasts have none.
          birth_year: The year of birth.
          death_year: The year of death. Empty if alive.
          death_event_id: How they died.
          name_slots: Their name.
          traits_json: Character and skills, 0 to 100 each: ambition, bravery, cruelty, greed, piety, skill_craft, skill_lore, skill_rule, skill_war.
          home_site_id: Where they live or lived. For a beast its lair.
          dynasty_id: Their ruling house, if any.
          entity_id: The realm they belong to, or belonged to when they died.
          goal_key: What someone alive wants most.
          goal_ref_kind: What the goal is about: an artifact or an entity.
          goal_ref_id: The id of that.
          upbringing_key: The way of life they grew up with.
          occupation_key: The work they learned. Empty for children, beasts and those of a ruling house.
        figure_link: What people are to each other. Most links are there twice, once from each side.
          figure_id: One person.
          other_figure_id: The other.
          link_type: What the other is to the first: link.parent means that the other is the parent.
          start_year: Since when.
          end_year: Until when. Empty if it lasts.
          strength: How strongly friends and rivals feel, 1 to 100.
          cause_event_id: What made it so.
        forebear: The first pair of all, and the first hero of each people.
          forebear_id: The number of the forebear, from 1.
          species_id: What they were.
          sex: The sex.
          name_slots: Their name.
          created_event_id: How they came into the world.
        holy_site: Places that a faith holds sacred.
          faith_entity_id: The faith.
          site_id: The place.
          reason_key: Why it is sacred.
          since_year: Since when.
          event_id: What happened there.
        lang_word: The words of the languages in this world, to say a name as its own people do.
          lang_key: The language.
          slot_key: The meaning.
          word: The word.
        market: The market of each living realm at the end.
          entity_id: The realm.
          good_key: The good.
          supply: Units a year that it has, with what comes in by trade.
          demand: Units a year that it needs.
          price: Coins for one unit.
        position_held: Thrones and offices.
          figure_id: Who held it.
          entity_id: In which realm.
          position_key: Which one. position.monarch, position.hold_lord, position.warden and position.warchief are thrones, by people; the others are offices.
          start_year: Since when.
          end_year: Until when. Empty if they still hold it.
        realm_custom: The customs of each realm.
          entity_id: The realm.
          facet: What the custom is about.
          custom_key: The custom. For facet.livelihood the way of life of most people.
        realm_economy: The books of each realm, one row a year.
          entity_id: The realm.
          year: The year.
          treasury: Coins in the treasury at the end of the year.
          income: Coins that came in.
          expenses: Coins that went out.
          population: How many people it has.
        realm_faith: What each realm believed, one row a year.
          entity_id: The realm.
          year: The year.
          faith_entity_id: Its faith.
          devotion: How devout it is, 0 to 100.
          favour: How much its gods like it, 0 to 100.
        realm_occupation: The work that is or was done in each realm.
          entity_id: The realm.
          occupation_key: The occupation, as in defs/occupations.json.
          workers: How many do it at the end. 0 if nobody does any more, or if the realm fell.
          since_year: Since when. 0 is before the chronicle.
          end_year: When the last ones gave it up. Empty if they did not.
          event_id: How it began there. If the realm always had it, how it began in the world, long before.
        realm_tech: What each realm knows how to do.
          entity_id: The realm.
          tech_key: The craft.
          year: Since when. 0 is before the chronicle.
          means_key: How it came to know it.
          event_id: When it learned it.
          source_entity_id: The realm it learned it from.
        region: Stretches of land or water with one climate and one name.
          region_id: The number of the region, as in grid.bin.
          name_slots: Its name. Unlike all others it is a list: two meanings, and then the word if it has one.
          biome_id: The biome, as in defs/biomes.json.
          cell_count: How many cells it has.
          bounds_json: The cells it lies between: [west, north, east, south].
        site: Towns, ruins and lairs.
          site_id: The number of the site, from 1.
          owner_entity_id: The realm that holds it. Empty for a ruin or a lair.
          cell_x: The cell, from the west.
          cell_y: The cell, from the north.
          type: What it is or was. site.lair is the home of a great beast.
          state: How it fares now.
          population_json: How many live there, by people.
          founded_event_id: How it began.
          ruined_event_id: What left it in ruins.
          layout_seed: A random number of its own, for a game that draws a map of it. It never changes.
          theme_key: What it should look like: its kind, or whose ruin it is, or whose lair.
          name_slots: Its name.
          livelihood_key: How its people get their food.
        site_occupation: How many do each kind of work in a site, at the end. Half of all people work.
          site_id: The site.
          occupation_key: The occupation.
          workers: How many do it.
        site_output: What each site makes in a year, at the end.
          site_id: The site.
          good_key: The good.
          amount: Units a year.
        site_snapshot: How each site fared, one row a year.
          site_id: The site.
          year: The year. 0 is how the chronicle began.
          population: How many lived there.
          wealth: 0 to 100.
          owner_entity_id: The realm that held it then.
        species: The tree of the peoples, from the first pair on.
          species_id: The number of the species, from 1.
          parent_species_id: The one it comes from. Empty for the first.
          race_key: The people of today that it is. Empty for one that is gone.
          name_slots: Its name. Empty for the peoples of today, whose name is that of the race.
          shaper_entity_id: The god that made it what it is.
          region_id: Where it began.
          cell_x: Where it began, from the west.
          cell_y: Where it began, from the north.
          biome_key: The land it was shaped by.
          change_key: What became different.
          emerged_year: When it began.
          emerged_event_id: How it began.
          ended_year: When it was gone. Empty for the peoples of today.
          ended_event_id: What became of it.
        story_seed: Open tensions, for a game to tell a story from. See "Story seeds".
          story_seed_id: The number of the seed, from 1.
          type: What it is about.
          importance: 0 to 100.
          cause_event_id: Where it comes from.
          params_json: The details. "cell_x" and "cell_y" say where a lost relic lies.
          era: 0 if it was there when the chronicle began, 1 if it was open at its end.
          status: Whether it is still open.
          resolved_event_id: What settled it.
          resolved_year: When that was.
          outcome_key: How it was settled.
        story_seed_party: Who and what a story seed is about.
          story_seed_id: The seed.
          role: The part they play in it.
          kind: The table to look in, as in event_participant.
          ref_id: The id in that table.
        territory_run: Which land belongs to which realm at the end, as stretches from west to east.
          entity_id: The realm.
          cell_y: The row of cells, from the north.
          x0: The first cell.
          x1: The last cell, which belongs to it too.
        trade_route: Goods that go from one realm to another.
          trade_route_id: The number of the route, from 1.
          from_entity_id: The realm that sells.
          to_entity_id: The realm that buys.
          from_site_id: Where the good comes from.
          to_site_id: Where it is sold.
          good_key: The good.
          volume: Units a year, in the last year.
          start_year: Since when.
          end_year: Until when. Empty if it is still open.
          opened_event_id: How it began.
          closed_event_id: How it ended.
        """;

    // The same for the other two files, by the names in them.
    private const string FileText = """
        manifest: What the world is and how it was made. It holds no date and no machine name.
          calendar.backstory_years: How many years the realms have behind them when the chronicle begins.
          calendar.chronicle_start_year: The first year that was played out month by month.
          calendar.chronicle_years: How many years were played out.
          calendar.note: The calendar in words.
          calendar.now_year: The present. Every table holds the world as it stands at the end of this year.
          content_hash: "sha256:" and the hash of the grid and all tables. Two worlds with the same hash are the same.
          defs_versions: The version of each file in defs/.
          format_version: The version of this format.
          generator_version: The version of the rules. The same seed and settings give the same world only within one version.
          grid: How grid.bin is laid out: file, header_bytes, cell_bytes, compression, order and fields.
          parameters.land_percent: How much of the world is land.
          parameters.temp_offset: How much warmer than usual it is, in degrees Celsius.
          parameters.world_size: Width and height in cells.
          seed: The seed, as text, because some JSON readers round large numbers.
          world_size: Width and height in cells.
          world_stats: How much of everything there is, to show in a list of worlds.
        cell: grid.bin has a header of 24 bytes and then all cells, compressed with zstd. The header is "HGRD", the layout version (u16), the bytes of one cell (u16), width and height (u32 each), 1 for zstd (u8), 3 empty bytes and the size of the cells before compression (u32). All numbers are little-endian. The cell at x, y is number y * width + x.
          elevation: Metres above the sea. In a lake it is the bed.
          temperature: The mean of the year, in degrees Celsius.
          drainage: How well water runs off, 0 to 100.
          rainfall: Millimetres a year.
          river_flow: Tenths of cubic metres a second. 0 is no river.
          biome_id: The biome, as in defs/biomes.json.
          geology_id: The rock, as in defs/geology.json.
          region_id: The region.
          resource_mask: Bit n is set if the resource with "bit": n in defs/resources.json is there.
          savagery: How wild and dangerous it is, 0 to 100.
          strangeness: How much magic is in the land, 0 to 100.
          fertility: How well things grow, 0 to 100.
          flow_direction: Where water flows next: 0 is north, then clockwise to 7, north-west. 255 is nowhere.
        """;

    /// <summary>Notes by table, and by "table.column".</summary>
    public static IReadOnlyDictionary<string, string> Tables { get; } = Parse(Text);

    /// <summary>Notes on manifest.json and grid.bin: "manifest", "manifest.seed", "cell", "cell.elevation" and so on.</summary>
    public static IReadOnlyDictionary<string, string> Files { get; } = Parse(FileText);

    private static Dictionary<string, string> Parse(string text)
    {
        var notes = new Dictionary<string, string>();
        string table = "";
        foreach (string line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = line.Trim().Split(": ", 2);
            bool isTable = line[0] != ' ';
            table = isTable ? parts[0] : table;
            notes.Add(isTable ? table : $"{table}.{parts[0]}", parts[1]);
        }
        return notes;
    }
}
