# XAML for Buitenzorg.UI

`Buitenzorg.UI` (BZUI.DLL) can build a control tree from XAML markup.
The loader is `Buitenzorg.UI.Xaml` (`userland/clr-apps/Buitenzorg.UI/Xaml.cs`).
It is a small runtime loader that uses reflection. There is no XAML compiler step, so the same `.dll` runs on .NET and on RustCLR.

## Loading

```csharp
// a whole window; `owner` is the code-behind
var w = Xaml.LoadWindow(MainXaml, owner: this, headless: false);

// any element; the result also holds the named elements
XamlResult r = Xaml.Load("<StackPanel><Button x:Name=\"ok\">OK</Button></StackPanel>");
Button ok = r.Find<Button>("ok");
```

Styles that are declared before an `Application` exists wait in `Xaml.Pending`. Call `Xaml.ApplyPendingStyles(app)` once the application has been created.

Errors are thrown as `XamlException`, and the message names the line: `XAML baris 3: Button tidak punya properti atau peristiwa 'Warna'`.

## What the markup can say

- **Elements** are Buitenzorg.UI controls and panels by class name.
  - Other namespaces are declared with `xmlns:p="using:My.Namespace"` or `clr-namespace:`.
  - `<Window Title=".." Width=".." Height="..">` becomes a real `Window`.
- **Attributes** are set in this order of preference:
  1. a styled property (`Background`, `Margin`, `CornerRadius`, ...);
  2. an attached property (`DockPanel.Dock`, `Grid.Row`, `Grid.Column`);
  3. a plain CLR property;
  4. otherwise, an event.
- **Value conversion:**
  - strings, numbers and booleans;
  - colours as `#RRGGBB` or by name;
  - `Auto`;
  - enums;
  - `Thickness` (`16` or `0,0,0,12`);
  - any type with a static `Parse`.
- **`x:Name`** puts the element into a field or property of the owner with that name, and into `XamlResult.Names`.
- **`Classes="a b"`** sets style classes.
- **Content** works in two ways:
  - child elements go to `Content`, `Children` or `Items`;
  - text inside an element becomes its content (`<Button>Simpan</Button>`).
- **Property elements** set a property from child markup:
  - `<Grid.RowDefinitions>` and `<Grid.ColumnDefinitions>`;
  - `<Window.Styles>`;
  - `<ComboBox.Items>`, with `<x:String>` entries.
- **Styles:** `<Style Selector="Button.simpan"><Setter Property=".." Value=".."/></Style>`. Selectors follow the toolkit's Avalonia rules.
- **Data templates:** `<DataTemplate DataType="{x:Type p:Plant}">` around one control. Its bindings see the item.
  - in `<ListBox.DataTemplates>` (or of any control) the item's type chooses the template;
  - in `<ListBox.ItemTemplate>` it draws every item;
  - in a `*.Resources` block with `x:Key` it is used as `ItemTemplate="{StaticResource key}"`.
- **Markup extensions:**
  - `{Binding Path}`: two-way by default for `TextBox.Text`, `IsChecked`, `Value`, `SelectedIndex`, `IsExpanded` and `IsPaneOpen`, one-way otherwise. The source is the element's `DataContext`, else the owner.
  - `{x:Static Type.Member}`.
  - `{StaticResource key}`.
  - `{x:Null}`.
- **Events:** `Click="OnSimpan"` names a method of the owner. The method may take the event's arguments or none at all.

## The sample: Formulir XAML

`userland/clr-apps/MXaml` (`run mxaml`, a tile in Managed Apps) is a registration form built entirely from XAML. It uses:

- a `DockPanel` and a two-column `Grid`;
- `TextBox`, `Slider`, `ComboBox` and `CheckBox` controls bound to a view model (`Pendaftar : ObservableObject`);
- a style with a class selector;
- two click handlers, one with arguments and one without.

`mxaml FILE.XAML` opens any XAML file in a window. Studio's F5 on a `.XAML` file does the same.

The self-test has 13 checks. It runs in the boot's `Managed --selftest` list:

```
dotnet MXaml.dll --selftest
rustnet run MXaml.dll -- --selftest
```

## Not supported

- Compiled XAML and `x:Class` code-behind generation.
- Control templates.
- `x:Bind`.
- Converters, `RelativeSource` and `ElementName` bindings.
- Resource dictionaries in separate files.

## RustCLR fixes made for this

These were fixed in RustCLR pin `962efd6`:

- `string.Split(',', ' ')`, which binds to the `params ReadOnlySpan<char>` overload;
- the message of an unhandled user exception;
- `Type.GetMethod("Invoke")` on a delegate type, and on inherited methods;
- `!0` in the parameter types of a method reached through a constructed type.

The loader uses only reflection that every runtime here has: `GetMethod("add_X")` instead of `GetEvent`, and a generic `XamlThunk` instead of `MakeGenericMethod`.
