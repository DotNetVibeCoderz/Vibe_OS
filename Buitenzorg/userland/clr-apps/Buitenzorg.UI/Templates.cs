// Buitenzorg.UI -- data templates chosen by the type of the item (Avalonia
// DataTemplates): a list of animals and plants draws each with its own
// template, and so does a ContentControl showing one of them.
//
//   app.DataTemplates.Add<Plant>(p => new PlantCard(p));
//   list.DataTemplates.Add<Animal>(a => new TextBlock(a.Name));
//   list.ItemsSource = mixed;
//
// Looked up from the control outwards: its own, its ancestors', then the
// application's. In one collection the first match wins, so put a derived type
// before its base. ItemTemplate / ContentTemplate, when set, win over all.

namespace Buitenzorg.UI;

/// <summary>Builds the control for a value, for every value of one type.</summary>
public class DataTemplate
{
    /// <summary>The type (or base type, or interface) this is for; null = any value.</summary>
    public Type? DataType { get; set; }
    /// <summary>A further condition, asked when the type fits.</summary>
    public Func<object, bool>? When { get; set; }
    public Func<object, Control> Build { get; set; }

    public DataTemplate(Type? type, Func<object, Control> build) { DataType = type; Build = build; }

    public static DataTemplate For<T>(Func<T, Control> build, Func<T, bool>? when = null) =>
        new DataTemplate(typeof(T), o => build((T)o)) { When = when == null ? null : o => when((T)o) };

    public bool Match(object item) => (DataType == null || DataType.IsInstanceOfType(item)) && (When == null || When(item));

    public static implicit operator Func<object, Control>(DataTemplate t) => t.Build;
}

public sealed class DataTemplates : List<DataTemplate>
{
    public void Add<T>(Func<T, Control> build, Func<T, bool>? when = null) => Add(DataTemplate.For(build, when));

    internal DataTemplate? For(object item)
    {
        foreach (var t in this) if (t.Match(item)) return t;
        return null;
    }
}

public partial class Control
{
    DataTemplates? _dataTemplates;

    /// <summary>Templates by type for the values shown below this control.</summary>
    public DataTemplates DataTemplates => _dataTemplates ??= new DataTemplates();

    /// <summary>The control a template by type builds for a value; null when none fits.</summary>
    internal Control? FromTemplate(object item)
    {
        for (Control? c = this; c != null; c = c.Parent)
            if (c._dataTemplates?.For(item) is DataTemplate t) return t.Build(item);
        return Application.Current?.DataTemplates.For(item)?.Build(item);
    }
}
