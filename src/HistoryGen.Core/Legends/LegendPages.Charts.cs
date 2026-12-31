namespace HistoryGen.Core.Legends;

/// <summary>A life as a bar on a line of years that it shares with other lives.</summary>
/// <param name="Died">Null if they still live.</param>
/// <param name="Reigns">The years on a throne.</param>
/// <param name="From">Where the line of years begins, which may lie before the chronicle.</param>
/// <param name="Branches">
/// For each step down the tree whether the branch goes on below this line. The last one is the step to this life. Empty without a tree.
/// </param>
public sealed record LegendLife(int Born, int? Died, IReadOnlyList<(int From, int To)> Reigns, int From, int To, IReadOnlyList<bool> Branches);

/// <param name="Realm">The place of the realm in the list of realms, for its colour. Null for several small ones together.</param>
/// <param name="Values">One for each year from 0 on.</param>
public sealed record LegendSeries(string Name, int? Realm, IReadOnlyList<int> Values);

/// <summary>How something grew and shrank over the years of the chronicle. Several series stand on top of one another.</summary>
/// <param name="Top">Says how much the highest point is.</param>
/// <param name="Wars">Years to mark below.</param>
public sealed record LegendChart(IReadOnlyList<LegendSeries> Series, string Top, IReadOnlyList<(int From, int To, string Name)> Wars)
{
    public int LastYear => Series[0].Values.Count - 1;
}

/// <summary>What the pages show as pictures: lives beside one another, and realms over the years.</summary>
public sealed partial class LegendPages
{
    /// <summary>More realms than these could not be told apart by their colours.</summary>
    private const int MostSeries = 7;

    /// <summary>The page says what its bars mean, and then come the lives.</summary>
    private void AddLives(Page page, string heading, IReadOnlyList<(int Figure, string Text, int Level, bool[] Branches)> lives)
    {
        Fact[] figures = [.. lives.Select(l => Facts.Get("figure", l.Figure))];
        int from = figures.Min(f => f.Number("birth_year"));
        int to = figures.Max(f => f.NumberOrNull("death_year") ?? Facts.EndYear);
        ILookup<int, (int, int)> reigns = Facts["position_held"].Where(IsReign)
            .ToLookup(p => p.Number("figure_id"), p => (p.Number("start_year"), p.NumberOrNull("end_year") ?? Facts.EndYear));
        page.Add(LineKind.Heading, Phrases[heading]);
        page.Add(LineKind.Body, Phrases.Fill(lives.Any(l => reigns.Contains(l.Figure)) ? "chart.lives_reigns" : "chart.lives", ("from", _plain.YearOf(from)), ("to", _plain.YearOf(to))));
        foreach (((int id, string text, int level, bool[] branches), Fact figure) in lives.Zip(figures))
        {
            page.Add(LineKind.Item, LegendBook.Capitalize(text), level: level);
            page.Lines[^1] = page.Lines[^1] with
            {
                Life = new LegendLife(figure.Number("birth_year"), figure.NumberOrNull("death_year"), [.. reigns[id]], from, Math.Max(to, from + 1), branches),
            };
        }
    }

    /// <summary>A name with the years of a life, as short as it can be: "Ragvor (23–84)".</summary>
    private string NameAndYears(int id)
    {
        Fact figure = Facts.Get("figure", id);
        int born = figure.Number("birth_year");
        int? died = figure.NumberOrNull("death_year");
        string years = (born, died) switch
        {
            ( > 0, { } end) => Phrases.Fill("chart.born_died", ("born", born), ("died", end)),
            ( > 0, null) => Phrases.Fill("chart.born", ("born", born)),
            (_, > 0 and var end) => Phrases.Fill("chart.died", ("died", end)),
            (_, null) => _plain.LifeOf(figure),
            _ => Phrases.Fill("chart.died", ("died", _plain.YearOf(died.Value))), // before the chronicle
        };
        return Phrases.Fill("legends.with_note", ("name", _book.Display("figure", id)), ("note", years));
    }

    /// <summary>How many towns each realm held, year by year, with a key to the colours.</summary>
    private void AddRealmsOverTime(Page page)
    {
        int[] realms = [.. Facts.Realms.Select(r => r.Number("entity_id"))];
        Dictionary<int, int[]> towns = realms.ToDictionary(r => r, _ => new int[Facts.EndYear + 1]);
        foreach (Fact town in Facts["site_snapshot"])
        {
            if (town.NumberOrNull("owner_entity_id") is { } owner && towns.TryGetValue(owner, out int[]? years))
            {
                years[town.Number("year")]++;
            }
        }
        int[] held = [.. realms.Where(r => towns[r].Max() > 0)];
        if (Facts.EndYear < 1 || held.Length == 0)
        {
            return;
        }
        // One place is for the others together, unless there is only one of them.
        int[] shown = held.Length <= MostSeries + 1 ? held : [.. held.OrderByDescending(r => towns[r].Max()).Take(MostSeries).OrderBy(r => Array.IndexOf(held, r))];
        int[] others = [.. held.Except(shown)];
        List<LegendSeries> series = [.. shown.Select(r => new LegendSeries(_plain.Display("entity", r), Array.IndexOf(realms, r), towns[r]))];
        if (others.Length > 0)
        {
            series.Add(new LegendSeries(Phrases["chart.others"], null, [.. Enumerable.Range(0, Facts.EndYear + 1).Select(y => others.Sum(r => towns[r][y]))]));
        }
        page.Add(LineKind.Heading, Phrases["chart.realms"]);
        AddChart(page, Phrases["chart.realms_hint"], new LegendChart(series, Phrases.Fill("chart.top_towns", ("count", Enumerable.Range(0, Facts.EndYear + 1).Max(y => series.Sum(s => s.Values[y])))), []));
        for (int i = 0; i < series.Count; i++)
        {
            int most = series[i].Values.Max();
            page.Add(LineKind.Item, LegendBook.Capitalize(i == shown.Length ? Phrases.Fill("legends.with_note", ("name", series[i].Name), ("note", Phrases.Join(others.Select(r => _book.Display("entity", r)))))
                : Phrases.Fill("legends.with_note", ("name", _book.Display("entity", shown[i])),
                    ("note", Phrases.Fill("chart.most_towns", ("count", most), ("when", _plain.YearOf(Math.Max(1, series[i].Values.TakeWhile(v => v < most).Count()))))))));
            page.Lines[^1] = page.Lines[^1] with { Key = (true, series[i].Realm) };
        }
    }

    /// <summary>How many people a realm had, year by year, and when it was at war.</summary>
    private void AddPeopleOverTime(Page page, int realm)
    {
        var people = new int[Facts.EndYear + 1];
        foreach (Fact year in Facts["realm_economy"].Where(e => e.Number("entity_id") == realm))
        {
            people[year.Number("year")] = year.Number("population");
        }
        if (people.Count(p => p > 0) < 2)
        {
            return;
        }
        (int, int, string)[] wars = [.. Facts["event_collection"].Where(w => SidesOf(w.Number("collection_id")).Contains(realm))
            .Select(w => (From: w.Number("start_year"), To: w.NumberOrNull("end_year") ?? Facts.EndYear, Name: LegendBook.Capitalize(_plain.Display("collection", w.Number("collection_id"))))).Where(w => w.To >= 0).Select(w => (Math.Max(0, w.From), w.To, w.Name))];
        page.Add(LineKind.Heading, Phrases["chart.people"]);
        AddChart(page, Phrases[wars.Length > 0 ? "chart.people_wars_hint" : "chart.people_hint"],
            new LegendChart([new LegendSeries(_plain.Display("entity", realm), Facts.Realms.TakeWhile(r => r.Number("entity_id") != realm).Count(), people)], Phrases.Fill("chart.top_people", ("count", Phrases.Number(people.Max()))), wars));
    }

    private static void AddChart(Page page, string caption, LegendChart chart)
    {
        page.Add(LineKind.Body, caption);
        page.Lines[^1] = page.Lines[^1] with { Chart = chart };
    }
}
