using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>
/// Puts widgets in rows and columns, and can take them all out again to arrange them anew:
/// a widget must leave its old box before it enters a new one.
/// </summary>
public sealed class Layout
{
    private readonly List<Container> _boxes = [];

    public void Clear()
    {
        foreach (Container box in _boxes)
        {
            box.Widgets.Clear();
        }
        _boxes.Clear();
    }

    public VerticalStackPanel Stack(int spacing, params Widget[] widgets) => Fill(new VerticalStackPanel { Spacing = spacing }, widgets);

    /// <summary>One row for each widget, as high as given.</summary>
    public Grid Rows(int spacing, params (ProportionType Height, Widget Widget)[] rows)
    {
        var grid = new Grid { RowSpacing = spacing };
        for (int i = 0; i < rows.Length; i++)
        {
            grid.RowsProportions.Add(new Proportion(rows[i].Height));
            Grid.SetRow(rows[i].Widget, i);
            Grid.SetColumn(rows[i].Widget, 0);
        }
        return Fill(grid, [.. rows.Select(r => r.Widget)]);
    }

    /// <summary>One column for each widget, as wide as given.</summary>
    /// <param name="isFull">Whether the columns take all the height there is.</param>
    public Grid Columns(int spacing, bool isFull, params (ProportionType Width, Widget Widget)[] columns)
    {
        var grid = new Grid { ColumnSpacing = spacing };
        for (int i = 0; i < columns.Length; i++)
        {
            grid.ColumnsProportions.Add(new Proportion(columns[i].Width));
            Grid.SetRow(columns[i].Widget, 0);
            Grid.SetColumn(columns[i].Widget, i);
        }
        if (isFull)
        {
            grid.DefaultRowProportion = new Proportion(ProportionType.Fill);
        }
        return Fill(grid, [.. columns.Select(c => c.Widget)]);
    }

    /// <summary>Columns of the same width.</summary>
    public Grid Even(int spacing, params Widget[] widgets) =>
        Columns(spacing, false, [.. widgets.Select(w => (ProportionType.Part, w))]);

    private T Fill<T>(T box, Widget[] widgets)
        where T : Container
    {
        foreach (Widget widget in widgets)
        {
            box.Widgets.Add(widget);
        }
        _boxes.Add(box);
        return box;
    }
}
