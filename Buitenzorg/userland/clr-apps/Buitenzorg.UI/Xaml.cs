// Buitenzorg.UI -- XAML: build a control tree from markup at run time
// (Avalonia / WPF syntax, read by a loader instead of a build-time compiler).
//
//   var ui = Xaml.Load(File.ReadAllText("MAIN.XAML"), owner: this);
//   ui.Find<TextBox>("nama").Text = "...";
//
// Elements are Buitenzorg.UI types (any default xmlns), or types of another
// namespace through xmlns:p="using:NS" / "clr-namespace:NS;assembly=A".
// Attributes set:
//   * styled properties by name, attached ones too (Grid.Row, DockPanel.Dock,
//     Canvas.Left, ToolTip.Tip),
//   * other public properties by reflection (Grid.RowDefinitions="Auto,*"),
//   * events: Click="OnSave" calls the owner's method OnSave (with or without
//     the event's arguments),
//   * Classes="a b", x:Name (Find, and the owner's field of that name).
// Values are converted to the property's type: numbers, bool, enums, colors
// (#RGB, #RRGGBB, #AARRGGBB, a few names), Thickness ("4" / "4,8" /
// "1,2,3,4"), "Auto" (= unset size), types with a static Parse(string).
// Markup extensions: {Binding Path[, Mode=TwoWay|OneWay]} (against the
// DataContext, refreshed on PropertyChanged), {x:Static Type.Member},
// {x:Null}, {StaticResource key} (elements with x:Key in a *.Resources block).
// Content: Panel children, ContentControl.Content, Border.Child, items of an
// ItemsControl / ComboBox / Menu / TreeView, TabItem in a TabControl, text as
// Text / Content. Property elements: <Button.Content>, <Grid.RowDefinitions>
// of RowDefinition Height=..., <Window.Styles> / <Application.Styles> of
// <Style Selector="..."><Setter Property="..." Value="..."/></Style>.
// Data templates: <DataTemplate DataType="{x:Type p:Plant}"> in
// <ListBox.ItemTemplate>, <X.DataTemplates> (chosen by the item's type) or a
// *.Resources block (x:Key, then {StaticResource key}).
// A <Window> root needs Title / Width / Height (its constructor's arguments).

using System.Collections;
using System.Reflection;

namespace Buitenzorg.UI;

/// <summary>Event adapters for handlers without the event's arguments (used by the XAML loader).</summary>
public sealed class XamlThunk { public Action? Call; public void Invoke() => Call!(); }
public sealed class XamlThunk<T> { public Action? Call; public void Invoke(T _) => Call!(); }
public sealed class XamlThunk<T1, T2> { public Action? Call; public void Invoke(T1 _, T2 __) => Call!(); }

/// <summary>A tree built from XAML: its root and the named elements.</summary>
public sealed class XamlResult
{
    public object Root { get; internal set; } = null!;
    public Dictionary<string, object> Names { get; } = new Dictionary<string, object>();
    public T? Find<T>(string name) where T : class => Names.TryGetValue(name, out var o) ? o as T : null;
}

public sealed class XamlException : Exception
{
    public int Line { get; }
    public XamlException(string message, int line) : base("XAML baris " + line + ": " + message) { Line = line; }
}

public static class Xaml
{
    /// <summary>Build the tree. `owner` receives x:Name fields and event
    /// handlers (a window's code-behind); `headless` is passed to a Window root.</summary>
    public static XamlResult Load(string xaml, object? owner = null, bool headless = false)
    {
        var root = XmlReader.Parse(xaml);
        var b = new Builder(owner, headless);
        b.Result.Root = b.Build(root, null);
        return b.Result;
    }

    /// <summary>Load a Window (`headless` for tests).</summary>
    public static Window LoadWindow(string xaml, object? owner = null, bool headless = false) =>
        Load(xaml, owner, headless).Root as Window ?? throw new XamlException("akarnya bukan <Window>", 1);

    // ---- the builder -------------------------------------------------------------------

    sealed class Builder
    {
        public readonly XamlResult Result = new XamlResult();
        readonly object? _owner;
        readonly bool _headless;
        readonly Dictionary<string, object?> _resources = new Dictionary<string, object?>();
        // prefix -> (namespace, assembly name or "")
        readonly List<(string Prefix, string Ns, string Asm)> _ns = new List<(string, string, string)>();

        public Builder(object? owner, bool headless) { _owner = owner; _headless = headless; }

        /// <summary>What a data template builds with: the names, resources and handlers of the
        /// markup around it. Its own x:Names stay its own (there is one set per item).</summary>
        Builder(Builder outer)
        {
            _owner = outer._owner;
            _headless = outer._headless;
            _inTemplate = true;
            foreach (var r in outer._resources) _resources[r.Key] = r.Value;
            _ns.AddRange(outer._ns);
        }
        readonly bool _inTemplate;

        // <DataTemplate DataType="{x:Type p:Plant}"> or DataType="p:Plant": its one
        // child is built again for every item, with the item as DataContext
        DataTemplate BuildTemplate(XmlNode e)
        {
            Type? type = null;
            foreach (var (name, value, line) in e.Attributes)
                if (name == "DataType" || name == "x:DataType") type = TypeName(value, line);
            if (e.Children.Count != 1) throw new XamlException("<DataTemplate> perlu tepat satu kontrol di dalamnya", e.Line);
            var node = e.Children[0];
            var kept = new Builder(this);
            return new DataTemplate(type, item =>
            {
                var c = new Builder(kept).Build(node, null) as Control ?? throw new XamlException("isi <DataTemplate> bukan kontrol", node.Line);
                c.DataContext = item;
                return c;
            });
        }

        Type TypeName(string value, int line)
        {
            string v = value.Trim();
            if (v.StartsWith("{x:Type") && v.EndsWith("}")) v = v.Substring(7, v.Length - 8).Trim();
            return ResolveType(v, line);
        }

        static string LocalName(string n) { int c = n.IndexOf(':'); return c < 0 ? n : n.Substring(c + 1); }
        static string Prefix(string n) { int c = n.IndexOf(':'); return c < 0 ? "" : n.Substring(0, c); }

        void ReadNamespaces(XmlNode e)
        {
            foreach (var (name, value, _) in e.Attributes)
            {
                if (name != "xmlns" && !name.StartsWith("xmlns:")) continue;
                string prefix = name == "xmlns" ? "" : name.Substring(6);
                string ns = "", asm = "";
                if (value.StartsWith("using:")) ns = value.Substring(6);
                else if (value.StartsWith("clr-namespace:"))
                {
                    string rest = value.Substring(14);
                    int semi = rest.IndexOf(';');
                    ns = semi < 0 ? rest : rest.Substring(0, semi);
                    int a = rest.IndexOf("assembly=");
                    if (a >= 0) asm = rest.Substring(a + 9);
                }
                else continue; // the default Avalonia / WPF URIs mean Buitenzorg.UI
                _ns.Add((prefix, ns, asm));
            }
        }

        Type ResolveType(string qname, int line)
        {
            string prefix = Prefix(qname), name = LocalName(qname);
            for (int i = _ns.Count - 1; i >= 0; i--)
            {
                if (_ns[i].Prefix != prefix) continue;
                var t = FindType(_ns[i].Ns + "." + name, _ns[i].Asm);
                if (t != null) return t;
                throw new XamlException("tipe '" + name + "' tidak ada di " + _ns[i].Ns, line);
            }
            if (prefix == "x")
            {
                switch (name)
                {
                    case "String": return typeof(string);
                    case "Int32": return typeof(int);
                    case "Double": return typeof(double);
                    case "Boolean": return typeof(bool);
                }
            }
            var ui = typeof(Control).Assembly.GetType("Buitenzorg.UI." + name);
            if (ui != null) return ui;
            throw new XamlException("tipe '" + name + "' tidak dikenal", line);
        }

        Type? FindType(string full, string asm)
        {
            if (asm.Length > 0)
            {
                try { var a = Assembly.Load(asm); var t = a.GetType(full); if (t != null) return t; } catch { }
            }
            if (_owner != null) { var t = _owner.GetType().Assembly.GetType(full); if (t != null) return t; }
            return typeof(Control).Assembly.GetType(full) ?? Type.GetType(full);
        }

        public object Build(XmlNode e, object? parent)
        {
            ReadNamespaces(e);
            if (LocalName(e.Name) == "DataTemplate")
            {
                var dt = BuildTemplate(e);
                foreach (var a in e.Attributes) if (a.Name == "x:Key") _resources[a.Value] = dt;
                return dt;
            }
            var type = ResolveType(e.Name, e.Line);
            // x:String and friends: the text is the value
            if (type == typeof(string)) return e.Text;
            if (type == typeof(int) || type == typeof(double) || type == typeof(bool)) return Convert(e.Text, type, e.Line)!;
            object obj = Create(type, e);
            if (obj is Style st) { BuildStyle(st, e); return st; }
            string? key = null;
            foreach (var (name, value, line) in e.Attributes)
            {
                if (name == "xmlns" || name.StartsWith("xmlns:")) continue;
                if (name == "x:Key") { key = value; continue; }
                if (name == "x:Class" || name == "x:DataType" || name.StartsWith("d:") || name.StartsWith("mc:")) continue;
                if (name == "x:Name" || name == "Name") { Name(obj, value); continue; }
                if (obj is Window && (name == "Width" || name == "Height" || name == "Title")) continue; // constructor
                SetAttribute(obj, name, value, line);
            }
            if (key != null) _resources[key] = obj;
            // children: property elements first set their property; the rest is content
            foreach (var child in e.Children)
            {
                string local = LocalName(child.Name);
                int dot = local.IndexOf('.');
                if (dot > 0 && IsTypeOrBase(type, local.Substring(0, dot)))
                    PropertyElement(obj, local.Substring(dot + 1), child);
                else AddContent(obj, Build(child, obj), child.Line);
            }
            if (e.Text.Trim().Length > 0) AddText(obj, e.Text.Trim(), e.Line);
            return obj;
        }

        static bool IsTypeOrBase(Type t, string name)
        {
            for (var b = t; b != null; b = b.BaseType) if (b.Name == name) return true;
            return false;
        }

        object Create(Type type, XmlNode e)
        {
            string? Attr(string n) { foreach (var a in e.Attributes) if (a.Name == n) return a.Value; return null; }
            if (type == typeof(Window))
            {
                int w = (int)(Convert(Attr("Width") ?? "640", typeof(int), e.Line) ?? 640);
                int h = (int)(Convert(Attr("Height") ?? "480", typeof(int), e.Line) ?? 480);
                return new Window(Attr("Title") ?? "", w, h, _headless);
            }
            if (type == typeof(Style)) return new Style(Attr("Selector") ?? throw new XamlException("<Style> tanpa Selector", e.Line));
            if (type == typeof(TabItem)) return new TabItem(Attr("Header") ?? "", null!);
            try { return Activator.CreateInstance(type) ?? throw new XamlException("tidak bisa membuat " + type.Name, e.Line); }
            catch (XamlException) { throw; }
            catch (Exception ex) { throw new XamlException("tidak bisa membuat " + type.Name + ": " + ex.Message, e.Line); }
        }

        void Name(object obj, string name)
        {
            Result.Names[name] = obj;
            if (obj is Control c) c.Name = name;
            if (_owner == null || _inTemplate) return;
            var f = _owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType.IsInstanceOfType(obj)) f.SetValue(_owner, obj);
            else
            {
                var p = _owner.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.CanWrite && p.PropertyType.IsInstanceOfType(obj)) p.SetValue(_owner, obj);
            }
        }

        // ---- attributes ------------------------------------------------------------------

        static UIProperty? StyledOf(Type type, string name)
        {
            int dot = name.IndexOf('.');
            if (dot > 0)
            {
                // attached (Grid.Row): reading the owner's field also runs its registration
                var owner = typeof(Control).Assembly.GetType("Buitenzorg.UI." + name.Substring(0, dot));
                var af = owner?.GetField(name.Substring(dot + 1) + "Property", BindingFlags.Public | BindingFlags.Static);
                if (af != null && af.GetValue(null) is UIProperty ap) return ap;
                return UIProperty.Find(name);
            }
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                var f = t.GetField(name + "Property", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
                if (f != null && f.GetValue(null) is UIProperty p) return p;
            }
            return null;
        }

        void SetAttribute(object obj, string name, string value, int line)
        {
            var type = obj.GetType();
            if (name == "Classes" && obj is Control cc)
            {
                foreach (var cls in value.Split(' ', StringSplitOptions.RemoveEmptyEntries)) cc.Classes.Add(cls);
                return;
            }
            // attached property of another type: Grid.Row, DockPanel.Dock
            var styled = StyledOf(type, name);
            if (styled != null && obj is UIObject uo)
            {
                if (IsExtension(value)) { Extension(obj, styled, null, value, line); return; }
                uo.SetLocal(styled, Convert(value, styled.ValueType, line));
                return;
            }
            var pi = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (pi != null && pi.CanWrite)
            {
                if (IsExtension(value)) { Extension(obj, null, pi, value, line); return; }
                pi.SetValue(obj, Convert(value, pi.PropertyType, line));
                return;
            }
            // an event: its add_ accessor (plain method reflection works on every runtime)
            var add = type.GetMethod("add_" + name);
            if (add != null && add.GetParameters().Length == 1) { Handler(obj, name, add, value, line); return; }
            throw new XamlException(type.Name + " tidak punya properti atau peristiwa '" + name + "'", line);
        }

        void Handler(object obj, string evName, MethodInfo add, string method, int line)
        {
            if (_owner == null) throw new XamlException("peristiwa " + evName + "=\"" + method + "\" perlu owner (code-behind)", line);
            var ht = add.GetParameters()[0].ParameterType;
            var invoke = ht.GetMethod("Invoke")!;
            int argc = invoke.GetParameters().Length;
            MethodInfo? target = null;
            foreach (var m in _owner.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (m.Name == method && (m.GetParameters().Length == argc || m.GetParameters().Length == 0)) { target = m; if (m.GetParameters().Length == argc) break; }
            if (target == null) throw new XamlException("metode '" + method + "' tidak ada di " + _owner.GetType().Name, line);
            Delegate d;
            if (target.GetParameters().Length == argc) d = Delegate.CreateDelegate(ht, _owner, target);
            else
            {
                // a handler without the event's arguments
                var owner = _owner;
                Action call = () => target.Invoke(owner, null);
                d = Adapt(ht, invoke, call, line);
            }
            add.Invoke(obj, new object[] { d });
        }

        // a handler that ignores the event's arguments: a thunk of the event's
        // parameter types (MakeGenericType, a parameterless constructor and a
        // field -- reflection every runtime here has)
        static Delegate Adapt(Type ht, MethodInfo invoke, Action call, int line)
        {
            var ps = invoke.GetParameters();
            Type tt = ps.Length switch
            {
                0 => typeof(XamlThunk),
                1 => typeof(XamlThunk<>).MakeGenericType(ps[0].ParameterType),
                2 => typeof(XamlThunk<,>).MakeGenericType(ps[0].ParameterType, ps[1].ParameterType),
                _ => throw new XamlException("peristiwa dengan " + ps.Length + " argumen perlu metode yang menerimanya", line),
            };
            object thunk = Activator.CreateInstance(tt)!;
            tt.GetField("Call")!.SetValue(thunk, call);
            return Delegate.CreateDelegate(ht, thunk, tt.GetMethod("Invoke")!);
        }

        static bool IsExtension(string v) => v.Length > 1 && v[0] == '{' && v[v.Length - 1] == '}' && !v.StartsWith("{}");

        // {Binding ...}, {x:Static ...}, {x:Null}, {StaticResource ...}
        void Extension(object obj, UIProperty? styled, PropertyInfo? clr, string value, int line)
        {
            string inner = value.Substring(1, value.Length - 2).Trim();
            int sp = inner.IndexOf(' ');
            string kind = sp < 0 ? inner : inner.Substring(0, sp);
            string args = sp < 0 ? "" : inner.Substring(sp + 1).Trim();
            Type target = styled?.ValueType ?? clr!.PropertyType;
            void Set(object? v)
            {
                if (styled != null) ((UIObject)obj).SetLocal(styled, v);
                else clr!.SetValue(obj, v);
            }
            switch (kind)
            {
                case "x:Null": Set(null); return;
                case "x:Static": Set(Coerce(StaticMember(args, line), target)); return;
                case "StaticResource":
                    if (!_resources.TryGetValue(args, out var res)) throw new XamlException("resource '" + args + "' tidak ada", line);
                    Set(Coerce(res, target));
                    return;
                case "Binding":
                {
                    string path = "", mode = "";
                    foreach (var part0 in args.Split(','))
                    {
                        string part = part0.Trim();
                        int eq = part.IndexOf('=');
                        if (eq < 0) { path = part; continue; }
                        string k = part.Substring(0, eq).Trim(), v = part.Substring(eq + 1).Trim();
                        if (k == "Path") path = v;
                        else if (k == "Mode") mode = v;
                    }
                    if (obj is not Control c) throw new XamlException("{Binding} hanya pada kontrol", line);
                    bool twoWay = mode == "TwoWay" || mode == "" && styled != null && TwoWayByDefault(c, styled);
                    Bind(c, styled, clr, target, path, twoWay);
                    return;
                }
            }
            throw new XamlException("ekstensi markup '{" + kind + "}' tidak didukung", line);
        }

        static bool TwoWayByDefault(Control c, UIProperty p) =>
            p == TextBox.TextProperty || p == ToggleButton.IsCheckedProperty || p.Name == "Value" || p.Name == "SelectedIndex"
            || p.Name == "IsExpanded" || p.Name == "IsPaneOpen";

        object? StaticMember(string text, int line)
        {
            int dot = text.LastIndexOf('.');
            if (dot <= 0) throw new XamlException("{x:Static " + text + "}: perlu Tipe.Anggota", line);
            var t = ResolveType(text.Substring(0, dot), line);
            string m = text.Substring(dot + 1);
            var f = t.GetField(m, BindingFlags.Public | BindingFlags.Static);
            if (f != null) return f.GetValue(null);
            var p = t.GetProperty(m, BindingFlags.Public | BindingFlags.Static);
            if (p != null) return p.GetValue(null);
            throw new XamlException(t.Name + "." + m + " tidak ada", line);
        }

        // a binding against the DataContext: refreshed when it changes or raises
        // PropertyChanged for the path's first name; two-way writes back
        static void Bind(Control c, UIProperty? styled, PropertyInfo? clr, Type target, string path, bool twoWay)
        {
            INotifyPropertyChanged? hooked = null;
            bool updating = false;
            string first = path;
            int d = path.IndexOf('.');
            if (d > 0) first = path.Substring(0, d);
            void Refresh()
            {
                var dc = c.DataContext;
                if (dc == null) return;
                object? v = path.Length == 0 || path == "." ? dc : ReadPath(dc, path);
                updating = true;
                try
                {
                    object? cv = Coerce(v, target);
                    if (styled != null) c.SetLocal(styled, cv); else clr!.SetValue(c, cv);
                }
                finally { updating = false; }
            }
            void OnSource(object sender, string name) { if (name == first || name == path || name == "") Refresh(); }
            void Hook()
            {
                if (hooked != null) hooked.PropertyChanged -= OnSource;
                hooked = c.DataContext as INotifyPropertyChanged;
                if (hooked != null) hooked.PropertyChanged += OnSource;
                Refresh();
            }
            c.DataContextChanged += Hook;
            if (twoWay && styled != null)
                c.PropertyChanged += p =>
                {
                    if (p != styled || updating || c.DataContext == null) return;
                    WritePath(c.DataContext, path, c.GetBoxed(styled));
                };
            Hook();
        }

        static object? ReadPath(object src, string path)
        {
            object? cur = src;
            foreach (var part in path.Split('.'))
            {
                if (cur == null) return null;
                var p = cur.GetType().GetProperty(part, BindingFlags.Public | BindingFlags.Instance);
                if (p != null) { cur = p.GetValue(cur); continue; }
                var f = cur.GetType().GetField(part, BindingFlags.Public | BindingFlags.Instance);
                cur = f?.GetValue(cur);
            }
            return cur;
        }

        static void WritePath(object src, string path, object? value)
        {
            int d = path.LastIndexOf('.');
            object? holder = d < 0 ? src : ReadPath(src, path.Substring(0, d));
            string name = d < 0 ? path : path.Substring(d + 1);
            if (holder == null) return;
            var p = holder.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(holder, Coerce(value, p.PropertyType)); return; }
            var f = holder.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            f?.SetValue(holder, Coerce(value, f.FieldType));
        }

        // ---- content -------------------------------------------------------------------------

        void AddContent(object parent, object child, int line)
        {
            if (child is Style s) { AddStyles(new List<Style> { s }); return; }
            switch (parent)
            {
                case Panel p when child is Control pc: p.Children.Add(pc); return;
                case Border b when child is Control bc: b.Child = bc; return;
                case Window w when child is Control wc: w.Content = wc; return;
                case TabControl tc when child is TabItem ti: tc.Add(ti.Header, (ti.Content as Control)!, ti.HeaderIcon); return;
                case ContentControl cc: cc.Content = child; return;
                case ComboBox cb: cb.Items.Add(child); return;
                case ItemsControl ic:
                {
                    var list = ic.ItemsSource as List<object> ?? new List<object>();
                    foreach (var o in ic.Items) if (o != null && !list.Contains(o)) list.Add(o);
                    list.Add(child);
                    ic.ItemsSource = list;
                    return;
                }
            }
            var items = parent.GetType().GetProperty("Items", BindingFlags.Public | BindingFlags.Instance)?.GetValue(parent) as IList;
            if (items != null) { items.Add(child); return; }
            var content = parent.GetType().GetProperty("Content", BindingFlags.Public | BindingFlags.Instance);
            if (content != null && content.CanWrite) { content.SetValue(parent, child); return; }
            throw new XamlException(parent.GetType().Name + " tidak bisa berisi " + child.GetType().Name, line);
        }

        void AddText(object parent, string text, int line)
        {
            switch (parent)
            {
                case TextBlock tb: tb.Text = text; return;
                case TextBox tx: tx.Text = text; return;
                case ContentControl cc: cc.Content = text; return;
            }
            var p = parent.GetType().GetProperty("Text", BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite && p.PropertyType == typeof(string)) { p.SetValue(parent, text); return; }
            if (parent is ItemsControl || parent is ComboBox) { AddContent(parent, text, line); return; }
            throw new XamlException(parent.GetType().Name + " tidak menerima teks", line);
        }

        void PropertyElement(object obj, string prop, XmlNode e)
        {
            if (prop == "DataTemplates" && obj is Control host)
            {
                foreach (var c in e.Children)
                    if (Build(c, obj) is DataTemplate dt) host.DataTemplates.Add(dt);
                    else throw new XamlException("<" + obj.GetType().Name + ".DataTemplates> hanya berisi <DataTemplate>", c.Line);
                return;
            }
            if (prop == "Styles") { var styles = new List<Style>(); foreach (var c in e.Children) if (Build(c, obj) is Style s) styles.Add(s); AddStyles(styles); return; }
            if (prop == "Resources") { foreach (var c in e.Children) Build(c, obj); return; }
            if (prop == "RowDefinitions" || prop == "ColumnDefinitions")
            {
                var parts = new List<string>();
                foreach (var c in e.Children)
                {
                    string size = "*";
                    foreach (var a in c.Attributes) if (a.Name == "Height" || a.Name == "Width") size = a.Value;
                    parts.Add(size);
                }
                SetAttribute(obj, prop, string.Join(",", parts), e.Line);
                return;
            }
            var type = obj.GetType();
            var styled = StyledOf(type, prop);
            var pi = type.GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
            var values = new List<object>();
            foreach (var c in e.Children) values.Add(Build(c, obj));
            if (e.Text.Trim().Length > 0) values.Add(e.Text.Trim());
            if (pi != null && pi.GetValue(obj) is IList list && !pi.CanWrite) { foreach (var v in values) list.Add(v); return; }
            if (values.Count != 1) throw new XamlException("<" + type.Name + "." + prop + "> perlu tepat satu nilai", e.Line);
            if (styled != null && obj is UIObject uo) { uo.SetLocal(styled, Coerce(values[0], styled.ValueType)); return; }
            if (pi != null && pi.CanWrite) { pi.SetValue(obj, Coerce(values[0], pi.PropertyType)); return; }
            throw new XamlException(type.Name + " tidak punya properti '" + prop + "'", e.Line);
        }

        void BuildStyle(Style st, XmlNode e)
        {
            // the selector's control type decides which property a setter names
            Type? target = null;
            string sel = st.Text;
            int end = 0;
            while (end < sel.Length && (char.IsLetterOrDigit(sel[end]) || sel[end] == '_')) end++;
            if (end > 0) target = typeof(Control).Assembly.GetType("Buitenzorg.UI." + sel.Substring(0, end));
            foreach (var c in e.Children)
            {
                if (LocalName(c.Name) != "Setter") throw new XamlException("<Style> hanya berisi <Setter>", c.Line);
                string? pn = null, pv = null;
                foreach (var a in c.Attributes) { if (a.Name == "Property") pn = a.Value; else if (a.Name == "Value") pv = a.Value; }
                if (pn == null) throw new XamlException("<Setter> tanpa Property", c.Line);
                var p = (target != null ? StyledOf(target, pn) : null) ?? UIProperty.Find(pn) ?? throw new XamlException("properti gaya '" + pn + "' tidak dikenal", c.Line);
                object? v = pv != null ? (IsExtension(pv) && pv.StartsWith("{x:Static") ? Coerce(StaticMember(pv.Substring(10, pv.Length - 11).Trim(), c.Line), p.ValueType) : Convert(pv, p.ValueType, c.Line))
                    : c.Children.Count == 1 ? Coerce(Build(c.Children[0], st), p.ValueType) : throw new XamlException("<Setter> tanpa Value", c.Line);
                st.Add(p, v);
            }
        }

        static void AddStyles(List<Style> styles)
        {
            if (styles.Count == 0) return;
            var app = Application.Current;
            if (app != null) app.Styles.AddRange(styles);
            else Pending.AddRange(styles);
        }

        // ---- conversion ------------------------------------------------------------------------

        static object? Coerce(object? v, Type t)
        {
            if (v == null) return null;
            if (t.IsInstanceOfType(v)) return v;
            if (v is DataTemplate dt && t == typeof(Func<object, Control>)) return dt.Build;
            if (v is string s) return Convert(s, t, 0);
            if (t == typeof(string)) return v.ToString();
            if (t == typeof(int) && v is IConvertible) return System.Convert.ToInt32(v);
            if (t == typeof(double) && v is IConvertible) return System.Convert.ToDouble(v);
            if (t == typeof(object)) return v;
            if (Nullable.GetUnderlyingType(t) is Type u) return Coerce(v, u);
            return v;
        }

        static readonly Dictionary<string, int> NamedColors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Transparent"] = Color.Transparent, ["White"] = 0xFFFFFF, ["Black"] = 0x000000, ["Red"] = 0xE5484D,
            ["Green"] = 0x30A46C, ["Blue"] = 0x3E63DD, ["Yellow"] = 0xF5D90A, ["Orange"] = 0xF76B15, ["Gray"] = 0x8B8D98,
            ["Grey"] = 0x8B8D98, ["LightGray"] = 0xD9D9E0, ["DarkGray"] = 0x60646C,
        };

        static readonly HashSet<string> SizeNames = new HashSet<string> { "Auto", "NaN" };

        public static object? Convert(string s, Type t, int line)
        {
            try
            {
                if (t == typeof(string) || t == typeof(object)) return s;
                if (Nullable.GetUnderlyingType(t) is Type u) return Convert(s, u, line);
                if (t == typeof(int))
                {
                    string v = s.Trim();
                    if (v.StartsWith("#")) return ParseColor(v, line);
                    if (NamedColors.TryGetValue(v, out int named)) return named;
                    if (SizeNames.Contains(v)) return -1;
                    if (v.StartsWith("0x") || v.StartsWith("0X")) return int.Parse(v.Substring(2), System.Globalization.NumberStyles.HexNumber);
                    return int.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
                }
                if (t == typeof(double)) return double.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture);
                if (t == typeof(long)) return long.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture);
                if (t == typeof(bool)) return bool.Parse(s.Trim());
                if (t.IsEnum) return Enum.Parse(t, s.Trim(), true);
                if (t == typeof(Thickness))
                {
                    var p = s.Split(',', ' ');
                    var n = new List<int>();
                    foreach (var x in p) if (x.Trim().Length > 0) n.Add(int.Parse(x.Trim()));
                    return n.Count switch
                    {
                        1 => new Thickness(n[0]),
                        2 => new Thickness(n[0], n[1]),
                        4 => new Thickness(n[0], n[1], n[2], n[3]),
                        _ => throw new FormatException("Thickness: 1, 2 atau 4 angka"),
                    };
                }
                var parse = t.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                if (parse != null) return parse.Invoke(null, new object[] { s });
            }
            catch (XamlException) { throw; }
            catch (Exception ex) { throw new XamlException("'" + s + "' bukan " + t.Name + " (" + ex.Message + ")", line); }
            throw new XamlException("tidak bisa mengubah '" + s + "' ke " + t.Name, line);
        }

        static int ParseColor(string v, int line)
        {
            string h = v.Substring(1);
            if (h.Length == 3) h = "" + h[0] + h[0] + h[1] + h[1] + h[2] + h[2];
            if (h.Length == 8) h = h.Substring(2); // the alpha is not used: colors are 0xRRGGBB
            if (h.Length != 6) throw new XamlException("warna '" + v + "': #RGB, #RRGGBB atau #AARRGGBB", line);
            return int.Parse(h, System.Globalization.NumberStyles.HexNumber);
        }
    }

    /// <summary>Styles read before an Application existed; added by <see cref="ApplyPendingStyles"/>.</summary>
    internal static readonly List<Style> Pending = new List<Style>();

    /// <summary>Add styles that XAML loaded before the Application was created.</summary>
    public static void ApplyPendingStyles(Application app)
    {
        if (Pending.Count == 0) return;
        app.Styles.AddRange(Pending);
        Pending.Clear();
    }

    /// <summary>Convert markup text to a type (what an attribute's value goes through).</summary>
    public static object? ConvertValue(string text, Type type) => Builder.Convert(text, type, 0);
}

// ---- a small XML reader (elements, attributes, text, comments, CDATA, entities) ----------

public sealed class XmlNode
{
    public string Name = "";
    public int Line;
    public List<(string Name, string Value, int Line)> Attributes = new List<(string, string, int)>();
    public List<XmlNode> Children = new List<XmlNode>();
    public string Text = "";
}

public static class XmlReader
{
    public static XmlNode Parse(string text)
    {
        char[] s = text.ToCharArray();
        int i = 0, line = 1;
        XmlNode? root = null;
        var stack = new List<XmlNode>();
        var sb = new System.Text.StringBuilder();
        void Fail(string m) => throw new XamlException(m, line);
        bool At(string w)
        {
            if (i + w.Length > s.Length) return false;
            for (int k = 0; k < w.Length; k++) if (s[i + k] != w[k]) return false;
            return true;
        }
        void Advance(int n) { for (int k = 0; k < n && i < s.Length; k++) { if (s[i] == '\n') line++; i++; } }
        void SkipTo(string w) { while (i < s.Length && !At(w)) Advance(1); if (i >= s.Length) Fail("'" + w + "' tidak ditemukan"); Advance(w.Length); }
        string NameAt()
        {
            int st = i;
            while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == ':' || s[i] == '.' || s[i] == '-')) i++;
            if (i == st) Fail("nama diharapkan");
            return new string(s, st, i - st);
        }
        void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) Advance(1); }
        string Decode(int from, int to)
        {
            var o = new System.Text.StringBuilder();
            for (int k = from; k < to; k++)
            {
                if (s[k] != '&') { o.Append(s[k]); continue; }
                int semi = k + 1;
                while (semi < to && semi - k < 10 && s[semi] != ';') semi++;
                string ent = semi < to && s[semi] == ';' ? new string(s, k + 1, semi - k - 1) : "";
                switch (ent)
                {
                    case "lt": o.Append('<'); break;
                    case "gt": o.Append('>'); break;
                    case "amp": o.Append('&'); break;
                    case "quot": o.Append('"'); break;
                    case "apos": o.Append('\''); break;
                    default:
                        if (ent.StartsWith("#x")) o.Append((char)System.Convert.ToInt32(ent.Substring(2), 16));
                        else if (ent.StartsWith("#")) o.Append((char)int.Parse(ent.Substring(1)));
                        else { o.Append('&'); continue; }
                        break;
                }
                k = semi;
            }
            return o.ToString();
        }
        while (i < s.Length)
        {
            if (At("<!--")) { SkipTo("-->"); continue; }
            if (At("<?")) { SkipTo("?>"); continue; }
            if (At("<![CDATA["))
            {
                Advance(9);
                int st = i;
                while (i < s.Length && !At("]]>")) Advance(1);
                if (stack.Count > 0) stack[stack.Count - 1].Text += new string(s, st, i - st);
                Advance(3);
                continue;
            }
            if (At("<!")) { SkipTo(">"); continue; }
            if (At("</"))
            {
                Advance(2);
                string name = NameAt();
                Ws();
                if (i >= s.Length || s[i] != '>') Fail("'>' diharapkan setelah </" + name);
                Advance(1);
                if (stack.Count == 0 || stack[stack.Count - 1].Name != name) Fail("</" + name + "> tidak cocok" + (stack.Count > 0 ? " dengan <" + stack[stack.Count - 1].Name + ">" : ""));
                var done = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (stack.Count == 0) root = done;
                continue;
            }
            if (s[i] == '<')
            {
                Advance(1);
                var e = new XmlNode { Line = line };
                e.Name = NameAt();
                while (true)
                {
                    Ws();
                    if (i >= s.Length) Fail("elemen <" + e.Name + "> tidak ditutup");
                    if (s[i] == '/' || s[i] == '>') break;
                    int aline = line;
                    string an = NameAt();
                    Ws();
                    if (i >= s.Length || s[i] != '=') Fail("'=' diharapkan setelah " + an);
                    Advance(1);
                    Ws();
                    if (i >= s.Length || s[i] != '"' && s[i] != '\'') Fail("nilai atribut " + an + " harus berkutip");
                    char q = s[i];
                    Advance(1);
                    int st = i;
                    while (i < s.Length && s[i] != q) Advance(1);
                    if (i >= s.Length) Fail("kutip atribut " + an + " tidak ditutup");
                    e.Attributes.Add((an, Decode(st, i), aline));
                    Advance(1);
                }
                if (stack.Count > 0) stack[stack.Count - 1].Children.Add(e);
                else if (root != null) Fail("hanya boleh satu elemen akar");
                if (s[i] == '/')
                {
                    Advance(1);
                    if (i >= s.Length || s[i] != '>') Fail("'>' diharapkan");
                    Advance(1);
                    if (stack.Count == 0) root = e;
                }
                else { Advance(1); stack.Add(e); }
                continue;
            }
            // text
            int ts = i;
            while (i < s.Length && s[i] != '<') Advance(1);
            if (stack.Count > 0) stack[stack.Count - 1].Text += Decode(ts, i);
            else if (new string(s, ts, i - ts).Trim().Length > 0) Fail("teks di luar elemen akar");
        }
        if (stack.Count > 0) Fail("<" + stack[stack.Count - 1].Name + "> tidak ditutup");
        return root ?? throw new XamlException("tidak ada elemen", 1);
    }
}
