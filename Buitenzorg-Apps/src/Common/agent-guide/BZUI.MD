# API of Buitenzorg.UI and Buitenzorg.App

Every public type with its own members; what it inherits is listed at its base type. Made by `src/Common/agent-guide/api`, do not edit.
How to use them: the examples in BUITENZORG.MD.

## Buitenzorg.UI

### class AppBand : Control
The head of an app's page.
- new AppBand(string title, string line, string mark, int tint, Action<DrawingContext, int, int, int, int> icon)
- override void Render(DrawingContext dc)
- static string Trim(string s, int width, int style)

### class Application
The application.
- new Application(ThemeVariant variant = Dark)
- static Application Current { get; }
- Styles Styles { get; }
- DataTemplates DataTemplates { get; }
- ThemeVariant ThemeVariant { get; }
- static bool IsInteractive { get; }
- void SetTheme(ThemeVariant variant)
- void Apply(Window w)
- bool RunOnce(Window w)
- void Run(Window w)

### class AppPicture
- new AppPicture(int[] pixels, int size)
- int[] Pixels
- int Size
- int Tint { get; }
- static AppPicture Load(string path)
- static AppPicture From(byte[] file)
- static AppPicture From(Picture p)
- static int TintOf(string name)
- static int Tile(int tint)
- void Draw(DrawingContext dc, int x, int y, int size, int tile)
- static void DrawGlyph(DrawingContext dc, IconKind kind, int tint, int x, int y, int size)
- static void DrawInitial(DrawingContext dc, string title, int tint, int x, int y, int size)

### class AutoCompleteBox : Control
A text box that suggests matching items in a dropdown (Avalonia AutoCompleteBox).
- List<string> ItemsSource { get; set; }
- int MinimumPrefixLength { get; set; }
- int MaxDropDownItems { get; set; }
- string Text { get; set; }
- string Watermark { get; set; }
- bool IsDropDownOpen { get; }
- event Action<AutoCompleteBox> SelectionChanged
- List<string> Matches(string text)
- override void Render(DrawingContext dc)
- bool Focus()

### static class BindingExtensions
Bindings (Avalonia compiled bindings and reflection bindings).
- static T Bind<T, TValue>(T control, StyledProperty<TValue> property, INotifyPropertyChanged source, Func<TValue> getter, string path = default)
- static T BindTwoWay<T, TValue>(T control, StyledProperty<TValue> property, INotifyPropertyChanged source, string path, Func<TValue> getter, Action<TValue> setter)
- static T BindPath<T>(T control, StyledProperty<string> property, string path)

### class Bitmap
A small 0xRRGGBB pixel image for Image.
- new Bitmap(int width, int height)
- int Width { get; }
- int Height { get; }
- int[] Pixels { get; }
- static Bitmap Create(int width, int height, Func<int, int, int> pixel)
- static Bitmap FromBmp(byte[] b)
- Bitmap Scale(int w, int h)

### class Border : Control
A decorator with background, border, corner radius, padding and shadow.
- Control Child { get; set; }

### struct BoxShadow
A drop shadow (Avalonia BoxShadow).
- new BoxShadow(int offsetX, int offsetY, int blur, int color, int alpha)
- int OffsetX
- int OffsetY
- int Blur
- int Color
- int Alpha
- bool IsEmpty { get; }
- static BoxShadow None { get; }

### class Button : ContentControl
- new Button(object content, Action<Button> click = default)
- static StyledProperty<ICommand> CommandProperty
- protected bool IsTouchTarget { get; }
- object CommandParameter { get; set; }
- bool IsDefault { get; set; }
- bool IsCancel { get; set; }
- FlyoutBase Flyout { get; set; }
- ICommand Command { get; set; }
- event Action<Button> Click
- protected override void OnAttached()
- void PerformClick()
- protected virtual void OnClick()
- protected override void OnPointerPressed(PointerEventArgs e)
- protected override void OnPointerReleased(PointerEventArgs e)
- protected override void OnKeyDown(KeyEventArgs e)
- protected override Control MakePresenter(object content)

### class Calendar : Control
A month view to pick a date (Avalonia Calendar).
- Date DisplayDate { get; set; }
- Date? SelectedDate { get; set; }
- event Action<Calendar> SelectedDateChanged

### class CalendarDatePicker : Control
A date field that opens a calendar flyout (Avalonia CalendarDatePicker).
- string Watermark { get; set; }
- Date? SelectedDate { get; set; }
- Calendar Calendar { get; }
- event Action<CalendarDatePicker> SelectedDateChanged
- override void Render(DrawingContext dc)

### class CalendarDayButton : Button
- new CalendarDayButton(int day)

### class Canvas : Panel
- static StyledProperty<int> LeftProperty
- static StyledProperty<int> TopProperty
- static void SetLeft(Control c, int v)
- static void SetTop(Control c, int v)

### class CheckBox : ToggleButton
- new CheckBox(string text, bool isChecked = false)
- protected override Size MeasureOverride(Size a)
- protected override void ArrangeOverride(Rect b)
- override void Render(DrawingContext dc)

### class Checks
Self-test bookkeeping.
- new Checks(string app)
- int Passed { get; }
- int Failed { get; }
- bool Ok { get; }
- void That(bool ok, string what)
- void Equal(string expected, string actual, string what)

### class Classes
The classes of a control (Avalonia Classes).
- int Count { get; }
- bool Contains(string name)
- void Add(string name)
- void Remove(string name)
- void Set(string name, bool on)

### static class Clock
Monotonic milliseconds.
- static long Now { get; }

### enum CollectionChange
Add, Remove, Replace, Reset

### static class Color
Colors are 0xRRGGBB ints.
- const int Transparent
- static int Rgb(int r, int g, int b)
- static int Mix(int a, int b, int t)
- static int Lighten(int c, int amount)
- static int Darken(int c, int amount)
- static int Parse(string s)

### class ComboBox : Control
A closed button showing the selection.
- new ComboBox(IEnumerable items, int selected = -1)
- static StyledProperty<int> SelectedIndexProperty
- string PlaceholderText { get; set; }
- Func<object, string> DisplayText { get; set; }
- Func<object, Control> ItemTemplate { get; set; }
- List<object> Items { get; }
- bool IsDropDownOpen { get; }
- int SelectedIndex { get; set; }
- object SelectedItem { get; }
- event Action<ComboBox> SelectionChanged
- void Open()
- void Close()
- override void Render(DrawingContext dc)

### class ComboBoxDropDown : Border

### class ComboBoxItem : ListBoxItem

### class ContentControl : Control
Hosts one piece of content.
- Func<object, Control> ContentTemplate { get; set; }
- object Content { get; set; }
- protected Control Presenter { get; }
- protected virtual void OnContentChanged()
- protected virtual Control MakePresenter(object content)
- protected override void OnAttached()

### class ContextMenu : StackPanelHost

### static class ContextMenus
Attaches a context menu.
- static T WithContextMenu<T>(T c, MenuFlyout menu)

### class Control : UIObject
- static StyledProperty<Thickness> MarginProperty
- static StyledProperty<Thickness> PaddingProperty
- static StyledProperty<int> WidthProperty
- static StyledProperty<int> HeightProperty
- static StyledProperty<int> MinWidthProperty
- static StyledProperty<int> MinHeightProperty
- static StyledProperty<int> MaxWidthProperty
- static StyledProperty<int> MaxHeightProperty
- static StyledProperty<HorizontalAlignment> HorizontalAlignmentProperty
- static StyledProperty<VerticalAlignment> VerticalAlignmentProperty
- static StyledProperty<bool> IsVisibleProperty
- static StyledProperty<bool> IsEnabledProperty
- static StyledProperty<int> BackgroundProperty
- static StyledProperty<int> BackgroundBottomProperty
- static StyledProperty<int> BorderBrushProperty
- static StyledProperty<int> BorderThicknessProperty
- static StyledProperty<int> CornerRadiusProperty
- static StyledProperty<BoxShadow> BoxShadowProperty
- static StyledProperty<int> ForegroundProperty
- static StyledProperty<FontWeight> FontWeightProperty
- static StyledProperty<int> FontSizeProperty
- static int MeasureCount
- static int ArrangeCount
- static int TouchTarget
- Control Parent { get; }
- string Name { get; set; }
- object Tag { get; set; }
- bool Focusable { get; set; }
- bool AcceptsTab { get; set; }
- bool IsHitTestVisible { get; set; }
- bool ClipToBounds { get; set; }
- Styles Styles { get; set; }
- List<Transition> Transitions { get; set; }
- Rect Bounds { get; }
- Size DesiredSize { get; }
- Classes Classes { get; }
- Classes PseudoClasses { get; }
- Window Window { get; }
- bool IsAttached { get; }
- Thickness Margin { get; set; }
- Thickness Padding { get; set; }
- int Width { get; set; }
- int Height { get; set; }
- int MinWidth { get; set; }
- int MinHeight { get; set; }
- int MaxWidth { get; set; }
- int MaxHeight { get; set; }
- HorizontalAlignment HorizontalAlignment { get; set; }
- VerticalAlignment VerticalAlignment { get; set; }
- bool IsVisible { get; set; }
- bool IsEnabled { get; set; }
- int Background { get; set; }
- int BackgroundBottom { get; set; }
- int BorderBrush { get; set; }
- int BorderThickness { get; set; }
- int CornerRadius { get; set; }
- BoxShadow BoxShadow { get; set; }
- int Foreground { get; set; }
- FontWeight FontWeight { get; set; }
- int FontSize { get; set; }
- int TextStyle { get; }
- object DataContext { get; set; }
- bool IsEffectivelyEnabled { get; }
- bool IsPointerOver { get; }
- bool IsPressed { get; }
- bool IsFocused { get; }
- protected bool IsTouchTarget { get; }
- FlyoutBase ContextFlyout { get; set; }
- PointerCursor? Cursor { get; set; }
- DataTemplates DataTemplates { get; }
- InputScope TextInputScope { get; }
- bool IsManipulationEnabled { get; set; }
- bool InertiaEnabled { get; set; }
- event Action<Control, PointerEventArgs> PointerPressed
- event Action<Control, PointerEventArgs> PointerReleased
- event Action<Control, PointerEventArgs> PointerMoved
- event Action<Control, PointerEventArgs> PointerWheelChanged
- event Action<Control> PointerEntered
- event Action<Control> PointerExited
- event Action<Control, KeyEventArgs> KeyDown
- event Action<Control> GotFocus
- event Action<Control> LostFocus
- event Action DataContextChanged
- event Action<Control> AttachedToWindow
- event Action<Control, SizeChangedEventArgs> SizeChanged
- event Action<Control, PointerEventArgs> MouseDown
- event Action<Control, PointerEventArgs> MouseUp
- event Action<Control, PointerEventArgs> MouseMove
- event Action<Control, PointerEventArgs> MouseWheel
- event Action<Control, PointerEventArgs> MouseClick
- event Action<Control, PointerEventArgs> MouseDoubleClick
- event Action<Control, PointerEventArgs> Tapped
- event Action<Control, PointerEventArgs> DoubleTapped
- event Action<Control, PointerEventArgs> RightTapped
- event Action<Control, ScrollEventArgs> ScrollGesture
- event Action<Control, ZoomEventArgs> ZoomRequested
- event Action<Control, PointerEventArgs> Hold
- event Action<Control, PointerEventArgs> OtherButtonPressed
- event Action<Control, PointerEventArgs> OtherButtonReleased
- event Action<Control, PointerEventArgs> ContextRequested
- event Action<Control, TouchEventArgs> Touched
- event Action<Control, GestureEventArgs> GestureRecognized
- event Action<Control, ManipulationDeltaEventArgs> ManipulationDelta
- event Action<Control, ManipulationCompletedEventArgs> ManipulationCompleted
- void BringIntoView()
- protected void AddVisualChild(Control c, int index = -1)
- protected void RemoveVisualChild(Control c)
- protected void ClearVisualChildren()
- protected virtual void OnAttached()
- IEnumerable<Control> Descendants()
- T FindControl<T>(string name)
- T FindAncestor<T>()
- void InvalidateStyle()
- protected override void OnPropertyChanged(UIProperty p)
- void InvalidateMeasure()
- void InvalidateVisual()
- void Measure(Size available)
- void Arrange(Rect rect)
- protected Rect ContentRect(Rect bounds)
- protected virtual Size MeasureOverride(Size available)
- protected virtual void ArrangeOverride(Rect bounds)
- protected virtual Rect ContentClip()
- protected virtual void RenderChildren(DrawingContext dc)
- virtual void Render(DrawingContext dc)
- protected void RenderChrome(DrawingContext dc, Rect r)
- protected virtual void RenderOverlay(DrawingContext dc)
- virtual Control HitTest(int x, int y)
- protected virtual void OnPointerPressed(PointerEventArgs e)
- protected virtual void OnPointerReleased(PointerEventArgs e)
- protected virtual void OnPointerMoved(PointerEventArgs e)
- protected virtual void OnPointerWheelChanged(PointerEventArgs e)
- protected virtual void OnMouseDown(PointerEventArgs e)
- protected virtual void OnMouseUp(PointerEventArgs e)
- protected virtual void OnMouseMove(PointerEventArgs e)
- protected virtual void OnMouseWheel(PointerEventArgs e)
- protected virtual void OnMouseClick(PointerEventArgs e)
- protected virtual void OnMouseDoubleClick(PointerEventArgs e)
- protected virtual void OnTapped(PointerEventArgs e)
- protected virtual void OnDoubleTapped(PointerEventArgs e)
- protected virtual void OnRightTapped(PointerEventArgs e)
- protected virtual void OnScrollGesture(ScrollEventArgs e)
- protected virtual void OnZoomRequested(ZoomEventArgs e)
- protected virtual void OnPointerEntered()
- protected virtual void OnPointerExited()
- protected virtual void OnKeyDown(KeyEventArgs e)
- protected virtual void OnKeyEvent(RawKeyEventArgs e)
- protected virtual bool OnRelativeMotion(int dx, int dy)
- protected virtual void OnGotFocus()
- protected virtual void OnLostFocus()
- protected virtual void OnHold(PointerEventArgs e)
- protected virtual void OnOtherButtonPressed(PointerEventArgs e)
- protected virtual void OnOtherButtonReleased(PointerEventArgs e)
- protected virtual void OnContextRequested(PointerEventArgs e)
- bool Focus()
- protected virtual PointerCursor? CursorAt(int x, int y)
- protected virtual void OnTouch(TouchEventArgs e)
- protected virtual void OnGesture(GestureEventArgs e)
- protected virtual void OnManipulationDelta(ManipulationDeltaEventArgs e)
- protected virtual void OnManipulationCompleted(ManipulationCompletedEventArgs e)

### class ControlList
The children of a panel (collection-initializable).
- int Count { get; }
- Control this[int i] { get; }
- void Add(Control c)
- void Insert(int index, Control c)
- void Remove(Control c)
- void Clear()
- int IndexOf(Control c)
- void AddRange(IEnumerable<Control> cs)
- IEnumerator<Control> GetEnumerator()

### class DataGrid : Control
Rows of items in sortable columns (Avalonia DataGrid, read-only).
- const int DoubleClickMs
- List<DataGridColumn> Columns { get; }
- int SelectedIndex { get; }
- object SelectedItem { get; }
- IEnumerable ItemsSource { get; set; }
- int RealizedRows { get; }
- int RowCount { get; }
- event Action<DataGrid> SelectionChanged
- event Action<DataGrid> ItemActivated
- DataGrid AddColumn(DataGridColumn c)
- void SortBy(int col)
- void Select(int i)
- void ScrollIntoView(int i)
- override void Render(DrawingContext dc)

### class DataGridColumn
A column of a DataGrid.
- new DataGridColumn(string header, Func<object, string> binding, string width = "*")
- string Header { get; }
- Func<object, string> Binding { get; }
- GridLength Width { get; }
- Func<object, long> SortKey { get; set; }
- TextAlignment Alignment { get; set; }

### class DataGridColumnHeader : Control
- override void Render(DrawingContext dc)

### class DataGridRow : Control
- bool IsSelected { get; }
- override void Render(DrawingContext dc)

### class DataTemplate
Builds the control for a value, for every value of one type.
- new DataTemplate(Type type, Func<object, Control> build)
- Type DataType { get; set; }
- Func<object, bool> When { get; set; }
- Func<object, Control> Build { get; set; }
- static DataTemplate For<T>(Func<T, Control> build, Func<T, bool> when = default)
- bool Match(object item)

### class DataTemplates : List<DataTemplate>
- void Add<T>(Func<T, Control> build, Func<T, bool> when = default)

### struct Date
A civil date without DateTime arithmetic (proleptic Gregorian).
- new Date(int y, int m, int d)
- int Year
- int Month
- int Day
- static string[] MonthNames
- static Date Today { get; }
- int DayOfWeek { get; }
- string LongText { get; }
- static bool IsLeap(int y)
- static int DaysIn(int y, int m)
- Date AddMonths(int n)
- bool SameDay(Date o)

### class Dialog : Control
A modal dialog with a dimmed backdrop (FluentAvalonia ContentDialog).
- static Dialog Show(Window w, string title, string message, string primary = "OK", string secondary = default, Action<bool> done = default)
- static Dialog Show(Window w, string title, Control body, string primary, string secondary, Action<bool> done)
- void Close()
- override void Render(DrawingContext dc)

### static class Dispatcher
Work posted to the UI loop from other threads (Avalonia Dispatcher.UIThread.Post).
- static void Post(Action a)

### class DispatcherTimer
A timer ticking on the UI loop (Avalonia DispatcherTimer).
- new DispatcherTimer(int intervalMs)
- int IntervalMs { get; set; }
- bool IsEnabled { get; }
- event Action Tick
- void Start()
- void Stop()
- static DispatcherTimer RunOnce(int ms, Action action)

### enum Dock
Left, Top, Right, Bottom

### class DockPanel : Panel
- static StyledProperty<Dock> DockProperty
- bool LastChildFill { get; set; }
- static void SetDock(Control c, Dock d)

### class DrawingContext
- int Ops { get; }
- Rect Clip { get; }
- static int Refused { get; }
- void PushClip(Rect r)
- void PopClip()
- void Clear(int color)
- void FillRect(Rect r, int color)
- void FillRoundRect(Rect r, int radius, int color)
- void StrokeRoundRect(Rect r, int radius, int color, int thickness = 1)
- void FillGradient(Rect r, int radius, int top, int bottom)
- void BlendRoundRect(Rect r, int radius, int color, int alpha)
- void Shadow(Rect r, int radius, BoxShadow s)
- void Line(int x0, int y0, int x1, int y1, int color)
- void Ellipse(Rect r, int color, bool fill)
- void Text(int x, int y, string text, int color, int style = 0)
- void TextIn(int x, int y, string text, int color, int font, int px)
- void MonoText(int x, int y, string text, int color, int style = 0)
- void Blit(int x, int y, int w, int h, int[] pixels)
- void DrawImage(object image, int x, int y)
- void DrawTerminal(Terminal terminal, int x, int y)
- void Present3D(Device3D device, int x, int y)

### class DropDownButton : Button
A button with a chevron that opens its Flyout (Avalonia DropDownButton).
- new DropDownButton(object content)
- override void Render(DrawingContext dc)

### class Expander : Control
A header that expands to show its content (Avalonia Expander).
- new Expander(string header, Control content = default, bool expanded = false)
- static StyledProperty<bool> IsExpandedProperty
- bool IsExpanded { get; set; }
- Control Content { get; set; }
- event Action<Expander> Expanded

### class Flyout : FlyoutBase
Any content in a flyout (Avalonia Flyout).
- new Flyout(Control content)
- Control Content { get; set; }

### abstract class FlyoutBase
Something shown in a popup next to a control (Avalonia FlyoutBase).
- PlacementMode Placement { get; set; }
- bool IsOpen { get; }
- event Action Opened
- event Action Closed
- protected virtual Control CreatePresenter()
- void ShowAt(Control target)
- void Hide()

### class FlyoutPresenter : Border

### static class Fonts
Font metrics of the kernel's monospaced bitmap fonts (three styles).
- const int UiFont
- const int MonoFont
- static bool Proportional { get; }
- static long Generation { get; }
- static int Px(int style)
- static int StyleOf(FontWeight weight, int size)
- static int GlyphWidth(int style)
- static int LineHeight(int style)
- static int Measure(string text, int style)
- static int MeasurePrefix(string text, int count, int style)
- static int Fit(string text, int width, int style)
- static int IndexAt(string text, int x, int style)
- static int Find(string family, bool bold = false)
- static int MeasureIn(int id, int px, string text)
- static ValueTuple<int, int, int> MetricsOf(int id, int px)
- static List<ValueTuple<int, string, bool, bool, string>> Installed()

### enum FontWeight
Normal, Bold

### class GestureEventArgs
- GestureKind Kind { get; }
- GesturePhase Phase { get; }
- int Parameter { get; }
- int X { get; }
- int Y { get; }
- double Scale { get; }
- int Angle { get; }
- SwipeDirection Direction { get; }
- int Speed { get; }
- bool Handled { get; set; }
- Control Source { get; }

### enum GestureKind
None, Tap, DoubleTap, LongPress, Swipe, Pinch, Rotate, Pan, EdgeSwipe

### enum GesturePhase
Begin, Update, End

### class GlyphTile : Control
A rounded tile with a glyph in it.
- new GlyphTile(IconKind kind, int tint, int size = 36)
- IconKind Kind { get; set; }
- int Tint { get; set; }
- int TileSize { get; set; }
- override void Render(DrawingContext dc)

### class Grid : Panel
- static StyledProperty<int> RowProperty
- static StyledProperty<int> ColumnProperty
- static StyledProperty<int> RowSpanProperty
- static StyledProperty<int> ColumnSpanProperty
- static StyledProperty<int> RowSpacingProperty
- static StyledProperty<int> ColumnSpacingProperty
- List<GridLength> Columns { get; }
- List<GridLength> Rows { get; }
- int RowSpacing { get; set; }
- int ColumnSpacing { get; set; }
- string ColumnDefinitions { set; }
- string RowDefinitions { set; }
- static void SetRow(Control c, int v)
- static void SetColumn(Control c, int v)
- static void SetRowSpan(Control c, int v)
- static void SetColumnSpan(Control c, int v)
- int ActualColumnWidth(int i)

### struct GridLength
- new GridLength(int value, GridUnit unit)
- int Value
- GridUnit Unit
- static GridLength Auto { get; }
- static GridLength Star(int weight = 1)
- static GridLength Pixel(int px)
- static GridLength Parse(string s)

### class GridSplitter : Control
Drag to resize the grid column to its left (Avalonia GridSplitter, columns).
- override void Render(DrawingContext dc)

### enum GridUnit
Pixel, Auto, Star

### enum HorizontalAlignment
Stretch, Left, Center, Right

### class HyperlinkButton : Button
- new HyperlinkButton(string text, Action<Button> click = default)
- override void Render(DrawingContext dc)

### interface ICommand
- event Action CanExecuteChanged
- bool CanExecute(object parameter)
- void Execute(object parameter)

### class Icon : Control
A small vector glyph drawn with lines and shapes (Avalonia PathIcon).
- new Icon(IconKind kind, int size = 16)
- IconKind Kind { get; set; }
- int IconSize { get; set; }
- override void Render(DrawingContext dc)
- static void Draw(DrawingContext dc, IconKind kind, Rect r, int c)

### enum IconKind
None, ChevronDown, ChevronUp, ChevronLeft, ChevronRight, Plus, Minus, Check, Close, Search, Menu, Folder, File, Gear, Play, Pause, Refresh, Sun, Moon, Leaf, Trash, Save, Clock, Grid, Cpu, Info, Warning, Home

### interface IItemList
Items by index.
- int Count { get; }
- object ItemAt(int index)

### class Image : Control
Shows a Bitmap (Avalonia Image), scaled once per size.
- Stretch Stretch { get; set; }
- Bitmap Source { get; set; }
- override void Render(DrawingContext dc)

### interface INotifyCollectionChanged
- event CollectionChangedHandler CollectionChanged

### interface INotifyPropertyChanged
- event PropertyChangedEventHandler PropertyChanged

### enum InputScope
Which on-screen keyboard layout a text control wants (bz-abi text_input).
None, Text, Number, Email, Password, Url

### class ItemsControl : Control
Shows a collection through a template (Avalonia ItemsControl).
- const int VirtualizeFrom
- bool IsVirtualizing { get; set; }
- Func<object, Control> ItemTemplate { get; set; }
- Func<Panel> ItemsPanel { get; set; }
- protected VirtualizingStackPanel VirtualRows { get; }
- protected Panel ItemsHost { get; }
- IReadOnlyList<object> Items { get; }
- int ItemCount { get; }
- IEnumerable ItemsSource { get; set; }
- protected virtual void OnContainerCreated(Control container, int index)
- void Regenerate()
- protected override void OnAttached()
- protected virtual void ReplacePanel(Panel old, Panel p)
- protected virtual void OnItemsChanged()
- protected Control BuildContent(object item)
- protected virtual Control CreateContainer(object item, int index)
- protected Control ContainerAt(int i)

### class KeyEventArgs
- char Key { get; }
- KeyModifiers Modifiers { get; }
- bool Handled { get; set; }
- Control Source { get; }

### enum KeyModifiers
None, Shift, Alt, Ctrl

### static class Keys
Keys as KEY_READ delivers them (navigation keys are private-use characters).
- const char Up
- const char Down
- const char Left
- const char Right
- const char Home
- const char End
- const char Delete
- const char PageUp
- const char PageDown
- const char Enter
- const char Tab
- const char Backspace
- const char Escape
- const char Space
- const char Rubout
- const char F1
- const char F2
- const char F3
- const char F4
- const char F5
- const char F6
- const char F7
- const char F8
- const char F9
- const char F10
- const char F11
- const char F12
- const char ShiftUp
- const char ShiftDown
- const char ShiftLeft
- const char ShiftRight
- const char ShiftHome
- const char ShiftEnd
- const char CtrlA
- const char CtrlC
- const char CtrlV
- const char CtrlX
- const char CtrlZ
- const char CtrlSpace
- const char Menu
- const char Insert
- const char CtrlY
- const char ShiftDelete
- static KeyModifiers? Simulated { get; set; }
- static KeyModifiers Held()
- static bool IsShifted(char c)
- static char Unshift(char c)
- static bool IsNavigation(char c)
- static bool IsPrintable(char c)

### static class Kit
- static Control Header(string eyebrow, string title, IconKind glyph, int tint, Control trailing = default)
- static Border Stat(string label, TextBlock value, Control extra = default)

### class Label : ContentControl
Text that focuses Target when clicked (Avalonia Label).
- Control Target { get; set; }

### static class LayoutExtensions
Fluent setters for layout and attached properties, so trees can be written in code.
- static T Row<T>(T c, int row, int span = 1)
- static T Col<T>(T c, int col, int span = 1)
- static T Cell<T>(T c, int row, int col)
- static T DockTo<T>(T c, Dock d)
- static T At<T>(T c, int left, int top)
- static T WithClass<T>(T c, string classes)
- static T WithMargin<T>(T c, Thickness m)
- static T WithTip<T>(T c, object tip)
- static T Named<T>(T c, string name)

### class LevelMeter : Control
How loud a sound is.
- double Left { get; }
- double Right { get; }
- double Peak { get; }
- void Show(double left, double right)
- override void Render(DrawingContext dc)

### class ListBox : ItemsControl
A selectable list (Avalonia ListBox), scrolled, keyboard-navigable.
- static StyledProperty<int> SelectedIndexProperty
- ScrollViewer ScrollViewer { get; }
- int SelectedIndex { get; set; }
- object SelectedItem { get; set; }
- event Action<ListBox> SelectionChanged
- event Action<ListBox> ItemActivated
- protected override void ReplacePanel(Panel old, Panel p)
- protected override void OnPropertyChanged(UIProperty p)
- protected override void OnContainerCreated(Control container, int index)
- void ScrollIntoView(int i)
- protected override void OnItemsChanged()
- protected override Control CreateContainer(object item, int index)
- protected override void OnKeyDown(KeyEventArgs e)
- protected override Size MeasureOverride(Size a)

### class ListBoxItem : ContentControl
- protected bool IsTouchTarget { get; }
- bool IsSelected { get; }
- override void Render(DrawingContext dc)

### class ManipulationCompletedEventArgs
- double TotalX { get; }
- double TotalY { get; }
- double TotalScale { get; }
- double TotalRotation { get; }
- double VelocityX { get; }
- double VelocityY { get; }
- bool AfterInertia { get; }

### class ManipulationDeltaEventArgs
- double DeltaX { get; }
- double DeltaY { get; }
- double Scale { get; }
- double Rotation { get; }
- double TotalX { get; }
- double TotalY { get; }
- double TotalScale { get; }
- double TotalRotation { get; }
- double OriginX { get; }
- double OriginY { get; }
- bool IsInertial { get; }
- int Contacts { get; }

### class Menu : Control
A horizontal menu bar (Avalonia Menu).
- IReadOnlyList<Control> Items { get; }
- Menu Add(MenuItem top)

### class MenuDropDown : StackPanelHost

### class MenuFlyout : FlyoutBase
A menu of commands in a flyout (Avalonia MenuFlyout).
- List<MenuItem> Items { get; }
- MenuFlyout Add(MenuItem m)

### class MenuFlyoutPresenter : StackPanelHost

### class MenuItem : Control
A command row of a menu (Avalonia MenuItem).
- new MenuItem(string header, Action<MenuItem> click = default, string gesture = "", IconKind glyph = None)
- string Header { get; set; }
- string InputGesture { get; set; }
- IconKind Glyph { get; set; }
- ICommand Command { get; set; }
- object CommandParameter { get; set; }
- List<MenuItem> Items { get; }
- bool IsSeparator { get; }
- event Action<MenuItem> Click
- static MenuItem Separator()
- MenuItem Add(MenuItem child)
- override void Render(DrawingContext dc)

### class Notification
- new Notification(string title, string message, NotificationType type = Information, int durationMs = 3500)
- string Title { get; }
- string Message { get; }
- NotificationType Type { get; }
- int DurationMs { get; }

### class NotificationCard : Control
- override void Render(DrawingContext dc)

### enum NotificationType
Information, Success, Warning, Error

### class NumericUpDown : Control
A number with +/- spinner buttons (Avalonia NumericUpDown).
- static StyledProperty<double> ValueProperty
- double Minimum { get; set; }
- double Maximum { get; set; }
- double Increment { get; set; }
- int Decimals { get; set; }
- double Value { get; set; }
- event Action<NumericUpDown> ValueChanged

### class ObservableCollection<T>
A list that reports changes to the ItemsControls showing it.
- new ObservableCollection<T>(IEnumerable<T> items)
- int Count { get; }
- T this[int index] { get; set; }
- event CollectionChangedHandler CollectionChanged
- void Add(T item)
- void Insert(int index, T item)
- void RemoveAt(int index)
- bool Remove(T item)
- int IndexOf(T item)
- bool Contains(T item)
- void Clear()
- void ResetWith(IEnumerable<T> items)
- IEnumerator<T> GetEnumerator()

### abstract class ObservableObject
Base class for view models (CommunityToolkit-style SetProperty).
- event PropertyChangedEventHandler PropertyChanged
- protected bool SetProperty<T>(ref T field, T value, string name = "")
- protected void OnPropertyChanged(string name = "")

### enum Orientation
Vertical, Horizontal

### class Panel : Control
- ControlList Children { get; }

### enum PlacementMode
Bottom, Top, Right, Left, Pointer, Center

### struct Point
- new Point(int x, int y)
- int X
- int Y

### enum PointerButton
Left, Right, Middle

### enum PointerCursor
Shapes of the pointer (bz-abi cursor).
Arrow, Hand, Text, SizeWE, SizeNS, SizeNWSE, SizeNESW, Move, Wait, Cross, No, None

### class PointerEventArgs
- int X { get; }
- int Y { get; }
- bool LeftButton { get; }
- PointerButton Button { get; }
- int ClickCount { get; }
- KeyModifiers Modifiers { get; }
- bool RightButton { get; }
- bool MiddleButton { get; }
- int WheelDelta { get; }
- bool Handled { get; set; }
- Control Source { get; }
- bool IsTouch { get; }

### class Popup
A light-dismiss overlay (Avalonia Popup).
- new Popup(Control child)
- Control Child { get; }
- Control PlacementTarget { get; set; }
- PlacementMode Placement { get; set; }
- bool IsLightDismiss { get; set; }
- Point PointerPosition { get; set; }
- bool IsOpen { get; }
- event Action Closed
- void Open(Window w)
- void Close()

### class ProgressBar : Control
- static StyledProperty<double> ValueProperty
- double Minimum { get; set; }
- double Maximum { get; set; }
- bool ShowProgressText { get; set; }
- double Value { get; set; }
- bool IsIndeterminate { get; set; }
- override void Render(DrawingContext dc)

### class RadioButton : ToggleButton
- new RadioButton(string text, string group = "")
- string GroupName { get; set; }
- override void Render(DrawingContext dc)

### static class RawKey
Raw key codes of press / release events (Window.RawKeys, games).
- const int Escape
- const int D1
- const int D2
- const int D3
- const int D4
- const int D5
- const int D6
- const int D7
- const int D8
- const int D9
- const int D0
- const int Backspace
- const int Tab
- const int Enter
- const int LeftCtrl
- const int LeftShift
- const int RightShift
- const int LeftAlt
- const int Space
- const int Q
- const int W
- const int E
- const int R
- const int T
- const int Y
- const int U
- const int I
- const int O
- const int P
- const int A
- const int S
- const int D
- const int F
- const int G
- const int H
- const int J
- const int K
- const int L
- const int Z
- const int X
- const int C
- const int V
- const int B
- const int N
- const int M
- const int F1
- const int F2
- const int F3
- const int F4
- const int F5
- const int F6
- const int F7
- const int F8
- const int F9
- const int F10
- const int F11
- const int F12
- const int Up
- const int Down
- const int Left
- const int Right
- const int Home
- const int End
- const int PageUp
- const int PageDown
- const int Delete
- const int RightCtrl
- const int RightAlt
- const int PadA
- const int PadB
- const int PadX
- const int PadY
- const int PadL
- const int PadR
- const int PadSelect
- const int PadStart
- const int PadUp
- const int PadDown
- const int PadLeft
- const int PadRight
- static int FromChar(char c)

### class RawKeyEventArgs
A raw key press or release (Control.OnKeyEvent).
- int Code { get; set; }
- bool Pressed { get; set; }
- bool Handled { get; set; }

### struct Rect
A rectangle in window (client) pixels.
- new Rect(int x, int y, int w, int h)
- int X
- int Y
- int Width
- int Height
- int Right { get; }
- int Bottom { get; }
- bool IsEmpty { get; }
- Point Center { get; }
- bool Contains(int px, int py)
- Rect Deflate(Thickness t)
- Rect Inflate(int d)
- Rect Intersect(Rect o)
- bool Covers(Rect o)

### class RelayCommand
A command from delegates (Avalonia ReactiveCommand / RelayCommand).
- new RelayCommand(Action execute, Func<bool> canExecute = default)
- new RelayCommand(Action<object> execute, Func<object, bool> canExecute = default)
- event Action CanExecuteChanged
- bool CanExecute(object parameter)
- void Execute(object parameter)
- void RaiseCanExecuteChanged()

### class RepeatButton : Button
A button that keeps clicking while held (Avalonia RepeatButton).
- new RepeatButton(object content, Action<Button> click = default)
- int Delay { get; set; }
- int Interval { get; set; }

### class ScrollEventArgs
Two fingers moved on a touch pad (ScrollGesture).
- int X { get; }
- int Y { get; }
- int DeltaX { get; }
- int DeltaY { get; }
- bool Handled { get; set; }
- Control Source { get; }

### class ScrollViewer : ContentControl
- static StyledProperty<int> VerticalOffsetProperty
- bool HorizontalScroll { get; set; }
- int HorizontalOffset { get; set; }
- int VerticalOffset { get; set; }
- int Extent { get; }
- int Viewport { get; }
- bool CanScroll { get; }
- int WheelStep { get; set; }
- void ScrollIntoView(Control c)

### class Selector
One selector alternative.
- static List<Selector> ParseList(string text)
- bool CouldMatchType(Control c)
- bool Matches(Control c)

### class Separator : Control

### class Setter
- new Setter(UIProperty property, object value)
- UIProperty Property { get; }
- object Value { get; }

### struct Size
- new Size(int w, int h)
- int Width
- int Height
- const int Infinite
- static Size Unbounded { get; }

### class SizeChangedEventArgs
A control or a window has another size.
- Size OldSize { get; }
- Size NewSize { get; }

### class Slider : Control
Minimum..Maximum with a draggable thumb (Avalonia Slider).
- static StyledProperty<double> ValueProperty
- double Minimum { get; set; }
- double Maximum { get; set; }
- double SmallChange { get; set; }
- double TickFrequency { get; set; }
- bool IsSnapToTickEnabled { get; set; }
- double Value { get; set; }
- event Action<Slider> ValueChanged
- override void Render(DrawingContext dc)

### class SplitButton : Button
A primary action plus a chevron that opens more (Avalonia SplitButton).
- new SplitButton(object content, Action<Button> click = default)
- override void Render(DrawingContext dc)

### class SplitView : Control
A pane beside (or over) the content that opens and closes with an animation (Avalonia SplitView).
- static StyledProperty<bool> IsPaneOpenProperty
- static StyledProperty<int> PaneWidthProperty
- int OpenPaneLength { get; set; }
- int CompactPaneLength { get; set; }
- SplitViewDisplayMode DisplayMode { get; set; }
- int PaneBackground { get; set; }
- bool IsPaneOpen { get; set; }
- Control Pane { get; set; }
- Control Content { get; set; }

### enum SplitViewDisplayMode
Inline, Overlay, CompactInline, CompactOverlay

### class StackPanel : Panel
- static StyledProperty<Orientation> OrientationProperty
- static StyledProperty<int> SpacingProperty
- Orientation Orientation { get; set; }
- int Spacing { get; set; }
- protected override Size MeasureOverride(Size a)
- protected override void ArrangeOverride(Rect b)

### class StackPanelHost : Border
A border hosting a vertical stack (menu presenters).
- StackPanel Stack { get; }

### enum Stretch
None, Uniform, Fill

### class Style
A style.
- new Style(string selector)
- List<Selector> Selectors { get; }
- List<Setter> Setters { get; }
- string Text { get; }
- void Add(UIProperty property, object value)
- bool Matches(Control c)

### class StyledProperty<T> : UIProperty
- T Default
- Type ValueType { get; }

### class Styles : List<Style>
A style list.
- static int Version { get; }
- void Add(Style s)
- void AddRange(IEnumerable<Style> s)
- void Clear()
- bool Remove(Style s)

### enum SwipeDirection
Right, Left, Down, Up

### class TabControl : Control
Tabs over pages (Avalonia TabControl).
- static StyledProperty<int> SelectedIndexProperty
- IReadOnlyList<TabItem> Tabs { get; }
- int SelectedIndex { get; set; }
- event Action<TabControl> SelectionChanged
- TabControl Add(string header, Control content, IconKind icon = None)
- override void Render(DrawingContext dc)

### class TabItem : ContentControl
- new TabItem(string header, Control content, IconKind icon = None)
- string Header { get; set; }
- IconKind HeaderIcon { get; set; }
- bool IsSelected { get; }
- override void Render(DrawingContext dc)

### class TerminalView : Control
Shows a Terminal.
- Terminal Terminal { get; set; }
- Func<char, KeyModifiers, bool> KeyFilter { get; set; }
- InputScope TextInputScope { get; }
- event Action<string> LinkOpened
- event Action<TerminalView> Changed
- override void Render(DrawingContext dc)

### enum TextAlignment
Left, Center, Right

### class TextBlock : Control
- new TextBlock(string text)
- static StyledProperty<string> TextProperty
- static StyledProperty<TextWrapping> TextWrappingProperty
- static StyledProperty<TextAlignment> TextAlignmentProperty
- static StyledProperty<TextTrimming> TextTrimmingProperty
- string Text { get; set; }
- TextWrapping TextWrapping { get; set; }
- TextAlignment TextAlignment { get; set; }
- TextTrimming TextTrimming { get; set; }
- static List<string> WrapPx(string text, int maxWidth, int style, bool wrap)
- static List<string> Wrap(string text, int maxChars, bool wrap)
- protected override Size MeasureOverride(Size a)
- override void Render(DrawingContext dc)

### class TextBox : Control
Editable text with a caret (Avalonia TextBox).
- static StyledProperty<string> TextProperty
- string Watermark { get; set; }
- bool AcceptsReturn { get; set; }
- bool IsReadOnly { get; set; }
- char PasswordChar { get; set; }
- InputScope InputScope { get; set; }
- InputScope TextInputScope { get; }
- int MaxLength { get; set; }
- int CaretIndex { get; set; }
- int SelectionStart { get; }
- int SelectionLength { get; }
- string SelectedText { get; }
- bool CanUndo { get; }
- bool CanRedo { get; }
- int FirstVisibleLine { get; }
- string Text { get; set; }
- event Action<TextBox> TextChanged
- void Select(int start, int length)
- void SelectAll()
- void ClearSelection()
- void Copy()
- void Cut()
- void Paste()
- void Undo()
- void Redo()
- protected override void OnContextRequested(PointerEventArgs e)
- protected override void OnPropertyChanged(UIProperty p)
- protected override void OnGotFocus()
- protected override void OnLostFocus()
- protected override Size MeasureOverride(Size a)
- protected override void OnKeyDown(KeyEventArgs e)
- protected override void OnPointerPressed(PointerEventArgs e)
- protected override void OnPointerMoved(PointerEventArgs e)
- protected override void OnPointerReleased(PointerEventArgs e)
- protected override void OnPointerWheelChanged(PointerEventArgs e)
- override void Render(DrawingContext dc)

### enum TextTrimming
None, CharacterEllipsis

### enum TextWrapping
NoWrap, Wrap

### static class Theme
- static int Bg
- static int BgBottom
- static int Surface
- static int SurfaceHi
- static int SurfaceLo
- static int Stroke
- static int StrokeSoft
- static int Text
- static int TextMuted
- static int TextFaint
- static int Accent
- static int AccentHi
- static int AccentLo
- static int OnAccent
- static int Sun
- static int Danger
- static int Info
- static int FocusRing
- static int Overlay
- static Action<ThemeVariant> Palette
- static ThemeVariant Variant { get; }
- static void Use(ThemeVariant v)
- static List<Style> BuildStyles()

### enum ThemeVariant
Dark, Light

### struct Thickness
Space around an element (left, top, right, bottom).
- new Thickness(int all)
- new Thickness(int horizontal, int vertical)
- new Thickness(int left, int top, int right, int bottom)
- int Left
- int Top
- int Right
- int Bottom
- int Horizontal { get; }
- int Vertical { get; }

### class ToggleButton : Button
- new ToggleButton(object content)
- static StyledProperty<bool> IsCheckedProperty
- bool IsChecked { get; set; }
- event Action<ToggleButton> IsCheckedChanged
- protected override void OnPropertyChanged(UIProperty p)
- protected override void OnClick()
- protected virtual void Toggle()

### class ToggleSwitch : ToggleButton
An on/off switch with a sliding knob (Avalonia ToggleSwitch).
- new ToggleSwitch(string header, bool on = false)
- static StyledProperty<int> KnobProperty
- string OnContent { get; set; }
- string OffContent { get; set; }
- override void Render(DrawingContext dc)

### class ToolTip : ContentControl
A hover hint (Avalonia ToolTip).
- static StyledProperty<object> TipProperty
- static void SetTip(Control c, object tip)
- static object GetTip(Control c)

### enum TouchAction
Down, Move, Up, Cancel

### class TouchEventArgs
- TouchAction Action { get; }
- int Id { get; }
- int X { get; }
- int Y { get; }
- int Count { get; }
- bool Handled { get; set; }
- Control Source { get; }

### class Transition
Animates a property between style values (Avalonia Transitions).
- new Transition(UIProperty property, int durationMs)
- UIProperty Property { get; }
- int DurationMs { get; }

### class TreeView : Control
A hierarchy of expandable nodes (Avalonia TreeView).
- TreeViewItem SelectedItem { get; }
- event Action<TreeView> SelectionChanged
- TreeView Add(TreeViewItem item)
- void Select(TreeViewItem item)

### class TreeViewItem : Control
A node of a TreeView.
- new TreeViewItem(object header, IconKind icon = None)
- object Header { get; }
- object Value { get; set; }
- List<TreeViewItem> Items { get; }
- bool IsExpanded { get; set; }
- TreeViewItem Add(TreeViewItem child)

### class TreeViewItemHeader : ContentControl
- bool IsSelected { get; }

### class UIObject
An object with styled properties (Avalonia's AvaloniaObject).
- event Action<UIProperty> PropertyChanged
- T GetValue<T>(StyledProperty<T> p)
- void SetValue<T>(StyledProperty<T> p, T value)
- bool IsSet(UIProperty p)
- void ClearValue(UIProperty p)
- protected virtual void OnPropertyChanged(UIProperty p)

### static class UIProperties
- static StyledProperty<T> Register<T>(string name, T defaultValue, bool inherits = false, bool affectsMeasure = false)

### abstract class UIProperty
- int Id { get; }
- string Name { get; }
- bool Inherits { get; }
- bool AffectsMeasure { get; }
- Type ValueType { get; }
- static UIProperty Find(string name)

### class UniformGrid : Panel
- int Rows { get; set; }
- int Columns { get; set; }
- int Spacing { get; set; }

### enum VerticalAlignment
Stretch, Top, Center, Bottom

### class VirtualizingStackPanel : StackPanel
- bool IsVirtual { get; }
- int RowCount { get; }
- int RealizedCount { get; }

### class Window : Control
- new Window(string title, int width, int height, bool headless = false)
- static StyledProperty<string> TitleProperty
- const int ManipulationSlop
- const int Compact
- const int Medium
- const int Expanded
- PointerCursor CursorRequested { get; }
- InputScope TextInputRequested { get; }
- int TouchCount { get; }
- Control ManipulationTarget { get; }
- bool InInertia { get; }
- int ClientWidth { get; }
- int ClientHeight { get; }
- bool IsActive { get; }
- bool IsClosed { get; }
- Control FocusedControl { get; }
- IReadOnlyList<Popup> Popups { get; }
- int Frames { get; }
- int LastFrameOps { get; }
- int Id { get; }
- bool IsFullscreen { get; }
- int SizeClass { get; }
- Control Content { get; set; }
- bool NeedsRender { get; }
- bool PointerLocked { get; }
- KeyModifiers Held { get; set; }
- bool RawKeys { get; set; }
- bool XYFocus { get; set; }
- event Action Resized
- event Action Activated
- event Action Deactivated
- event Action<KeyEventArgs> UnhandledKey
- event Action Closing
- event Func<bool> CloseRequested
- event Action<int, int> RelativeMotion
- void DispatchTouch(TouchAction action, int id, int x, int y, int count)
- void DispatchGesture(GestureKind kind, GesturePhase phase, int parameter, int x, int y)
- void StepInertia(long elapsedMs)
- void SimulateTouchDown(int id, int x, int y, long at = -1)
- void SimulateTouchMove(int id, int x, int y, long at = -1)
- void SimulateTouchUp(int id, int x, int y, long at = -1)
- void Resize(int width, int height)
- bool SetFullscreen(bool on)
- void Adaptive(Action<int> apply)
- void InvalidateLayout()
- void InvalidateVisual()
- void Close()
- void RequestClose()
- void SimulateCloseRequest()
- void UpdateLayout()
- void RenderFrame()
- override void Render(DrawingContext dc)
- void RestyleAll()
- bool SetPointerLock(bool on)
- void DispatchRelative(int dx, int dy)
- void DispatchWheel(int x, int y, int notches)
- void DispatchScroll(int x, int y, int dx, int dy)
- bool DispatchZoom(int x, int y, double factor, bool pinch)
- void SetActive(bool on)
- void DispatchPointer(int kind, int x, int y, bool left)
- void DispatchButton(PointerButton button, bool down, int x, int y)
- bool RequestContext(Control c, int x, int y)
- bool IsKeyDown(int code)
- void DispatchKeyEvent(int code, bool pressed)
- void SimulateKeyEvents(string keys)
- void DispatchKey(char key)
- void MoveFocus()
- bool MoveFocus(char direction)
- void SimulatePointer(int kind, int x, int y)
- void SimulateClick(Control c)
- void SimulateRightClick(Control c)
- void SimulateClickAt(int x, int y)
- void SimulateKeys(string keys)

### class WindowNotificationManager
Toasts in the bottom-right corner (Avalonia WindowNotificationManager).
- new WindowNotificationManager(Window w)
- int MaxItems { get; set; }
- void Show(Notification n)

### class WrapPanel : Panel
- Orientation Orientation { get; set; }
- int ItemSpacing { get; set; }
- int LineSpacing { get; set; }
- int ItemWidth { get; set; }
- int ItemHeight { get; set; }

### static class Xaml
- static XamlResult Load(string xaml, object owner = default, bool headless = false)
- static Window LoadWindow(string xaml, object owner = default, bool headless = false)
- static void ApplyPendingStyles(Application app)
- static object ConvertValue(string text, Type type)

### class XamlException : Exception
- new XamlException(string message, int line)
- int Line { get; }

### class XamlResult
A tree built from XAML.
- object Root { get; }
- Dictionary<string, object> Names { get; }
- T Find<T>(string name)

### class XamlThunk
Event adapters for handlers without the event's arguments (used by the XAML loader).
- Action Call
- void Invoke()

### class XamlThunk<T>
- Action Call
- void Invoke(T _)

### class XamlThunk<T1, T2>
- Action Call
- void Invoke(T1 _, T2 __)

### class XmlNode
- string Name
- int Line
- List<ValueTuple<string, string, int>> Attributes
- List<XmlNode> Children
- string Text

### static class XmlReader
- static XmlNode Parse(string text)

### class ZoomEventArgs
Larger or smaller (ZoomRequested).
- int X { get; }
- int Y { get; }
- double Factor { get; }
- bool IsPinch { get; }
- bool Handled { get; set; }
- Control Source { get; }

## Buitenzorg.App

### enum Buitenzorg.AI.Accelerator
Where a model's matrix products run.
Auto, Cpu, Gpu

### enum Buitenzorg.AI.AiCapability
What a provider can do.
None, Chat, Image, Decision, Caption, Audio

### abstract class Buitenzorg.AI.AIContent

### class Buitenzorg.AI.AiException : Exception
- new AiException(string message)
- int Status { get; set; }

### class Buitenzorg.AI.AiProvider
One configured AI service.
- string Name { get; set; }
- string Kind { get; set; }
- string Endpoint { get; set; }
- string Model { get; set; }
- string Label { get; set; }
- string KeyName { get; set; }
- string Options { get; set; }
- bool IsLocal { get; }
- string SecretName { get; }
- bool HasKey { get; }
- string MaskedKey { get; }
- AiCapability Capabilities { get; }
- AudioKind AudioKind { get; }
- string Where { get; }
- string Option(string key)

### static class Buitenzorg.AI.AiProviders
The configured AI services and clients for them.
- static ValueTuple<string, string>[] Kinds
- static AiProvider LocalChat
- static AiProvider LocalImage
- static AiProvider LocalMusic
- const string ConfigFile
- static List<AiProvider> All()
- static List<AiProvider> With(AiCapability cap)
- static AiProvider Find(string name)
- static bool Save(AiProvider p)
- static bool Remove(string name, bool deleteKey = true)
- static bool ValidName(string n)
- static bool SetKey(AiProvider p, string key)
- static IChatClient CreateChatClient(AiProvider p)
- static IImageGenerator CreateImageGenerator(AiProvider p)
- static IDecisionClient CreateDecisionClient(AiProvider p)
- static IAudioGenerator CreateAudioGenerator(AiProvider p)
- static ReplicateCaptioner CreateCaptioner(AiProvider p)
- static IChatClient CreateChatClient(string name)
- static IImageGenerator CreateImageGenerator(string name)

### class Buitenzorg.AI.AnthropicChatClient : ChatClientBase
Anthropic's Messages API (https://api.anthropic.com/v1/messages).
- new AnthropicChatClient(string apiKey, string model, string endpoint = "https://api.anthropic.com", string workspace = default)
- ChatClientMetadata Metadata { get; }

### class Buitenzorg.AI.AudioGenerationOptions
- AudioKind Kind { get; set; }
- double? DurationSeconds { get; set; }
- string Voice { get; set; }
- string ModelId { get; set; }
- int Variant { get; set; }

### class Buitenzorg.AI.AudioGenerationResponse
- DataContent Audio { get; set; }
- string ModelId { get; set; }
- TimeSpan Duration { get; set; }
- string Description { get; set; }

### abstract class Buitenzorg.AI.AudioGeneratorBase
- string ProviderName { get; }
- protected virtual AudioGenerationResponse Make(string prompt, AudioGenerationOptions options)
- AudioGenerationResponse Generate(string prompt, AudioGenerationOptions options = default)
- Task<AudioGenerationResponse> GenerateAsync(string prompt, AudioGenerationOptions options = default, CancellationToken cancellationToken = default)
- virtual void Dispose()

### enum Buitenzorg.AI.AudioKind
Speech, SoundEffect, Music

### abstract class Buitenzorg.AI.ChatClientBase
Base for the clients here.
- ChatClientMetadata Metadata { get; }
- protected virtual ChatResponse Respond(List<ChatMessage> messages, ChatOptions options)
- ChatResponse GetResponse(IEnumerable<ChatMessage> messages, ChatOptions options = default)
- Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions options = default, CancellationToken cancellationToken = default)
- virtual IEnumerable<ChatResponseUpdate> GetStreamingResponse(IEnumerable<ChatMessage> messages, ChatOptions options = default)
- virtual object GetService(Type serviceType, object serviceKey = default)
- virtual void Dispose()

### static class Buitenzorg.AI.ChatClientExtensions
- static ChatResponse GetResponse(IChatClient c, string prompt, ChatOptions options = default)
- static Task<ChatResponse> GetResponseAsync(IChatClient c, string prompt, ChatOptions options = default, CancellationToken ct = default)
- static ChatClientMetadata GetMetadata(IChatClient c)

### class Buitenzorg.AI.ChatClientMetadata
Who answers (GetService(typeof(ChatClientMetadata))).
- new ChatClientMetadata(string providerName = default, Uri providerUri = default, string defaultModelId = default)
- string ProviderName { get; }
- Uri ProviderUri { get; }
- string DefaultModelId { get; }

### class Buitenzorg.AI.ChatMessage
- new ChatMessage(ChatRole role, string text)
- new ChatMessage(ChatRole role, IEnumerable<AIContent> contents)
- ChatRole Role { get; set; }
- List<AIContent> Contents { get; }
- string Text { get; }

### class Buitenzorg.AI.ChatOptions
- string ModelId { get; set; }
- float? Temperature { get; set; }
- int? MaxOutputTokens { get; set; }
- float? TopP { get; set; }
- List<string> StopSequences { get; set; }
- string Instructions { get; set; }

### class Buitenzorg.AI.ChatResponse
- new ChatResponse(ChatMessage m)
- List<ChatMessage> Messages { get; }
- string ModelId { get; set; }
- string FinishReason { get; set; }
- UsageDetails Usage { get; set; }
- TimeSpan Duration { get; set; }
- string Text { get; }

### class Buitenzorg.AI.ChatResponseUpdate
- ChatRole Role { get; set; }
- string Text { get; set; }

### struct Buitenzorg.AI.ChatRole
- new ChatRole(string value)
- string Value { get; }
- static ChatRole System { get; }
- static ChatRole User { get; }
- static ChatRole Assistant { get; }
- static ChatRole Tool { get; }

### static class Buitenzorg.AI.ComputeDevice
The machine's compute backend (what Auto uses).
- static string Name { get; }

### class Buitenzorg.AI.DataContent : AIContent
Bytes with a media type (a picture, a sound).
- new DataContent(byte[] data, string mediaType)
- byte[] Data { get; }
- string MediaType { get; }
- string Uri { get; }

### class Buitenzorg.AI.DecisionAnswer
- string Name { get; set; }
- double Value { get; set; }
- string Choice { get; set; }
- double Confidence { get; set; }
- List<KeyValuePair<string, double>> Probabilities { get; }

### enum Buitenzorg.AI.DecisionKind
YesNo, Choice, Score

### class Buitenzorg.AI.DecisionQuestion
- string Name { get; set; }
- DecisionKind Kind { get; set; }
- string Instructions { get; set; }
- List<KeyValuePair<string, string>> Criteria { get; }

### class Buitenzorg.AI.DecisionResponse
- List<DecisionAnswer> Answers { get; }
- string ModelId { get; set; }
- TimeSpan Duration { get; set; }
- long InputTokens { get; set; }
- DecisionAnswer this[string name] { get; }

### class Buitenzorg.AI.ElevenLabsAudioGenerator : AudioGeneratorBase
ElevenLabs (https://api.elevenlabs.io, header xi-api-key).
- new ElevenLabsAudioGenerator(string apiKey, AudioKind kind, string model = default, string voice = default)
- const string Api
- const string DefaultVoice
- string ProviderName { get; }
- AudioKind Kind { get; }

### class Buitenzorg.AI.Generation
A generation in progress (Int64)).
- bool IsDone { get; }
- string Text { get; }
- string Next()

### interface Buitenzorg.AI.IAudioGenerator
- Task<AudioGenerationResponse> GenerateAsync(string prompt, AudioGenerationOptions options = default, CancellationToken cancellationToken = default)

### interface Buitenzorg.AI.IChatClient
- Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions options = default, CancellationToken cancellationToken = default)
- object GetService(Type serviceType, object serviceKey = default)

### interface Buitenzorg.AI.IDecisionClient
- DecisionResponse Decide(string state, IEnumerable<DecisionQuestion> questions)

### interface Buitenzorg.AI.IImageGenerator
- Task<ImageGenerationResponse> GenerateAsync(ImageGenerationRequest request, ImageGenerationOptions options = default, CancellationToken cancellationToken = default)
- object GetService(Type serviceType, object serviceKey = default)

### class Buitenzorg.AI.ImageGenerationOptions
- int Count { get; set; }
- int Width { get; set; }
- int Height { get; set; }
- string ModelId { get; set; }
- string MediaType { get; set; }
- int Variant { get; set; }

### class Buitenzorg.AI.ImageGenerationRequest
- new ImageGenerationRequest(string prompt)
- string Prompt { get; set; }
- List<AIContent> OriginalImages { get; set; }

### class Buitenzorg.AI.ImageGenerationResponse
- List<AIContent> Contents { get; }
- string ModelId { get; set; }
- TimeSpan Duration { get; set; }
- int[] Pixels { get; set; }
- int PixelWidth { get; set; }
- int PixelHeight { get; set; }

### static class Buitenzorg.AI.ImageGenerator
Text-to-image.
- static bool IsSimulated { get; }
- static int LastUnderstood { get; }
- static int[] Generate(string prompt, int width, int height, int variant = 0)
- static string Describe(string prompt)

### abstract class Buitenzorg.AI.ImageGeneratorBase
- ImageGeneratorMetadata Metadata { get; }
- protected virtual ImageGenerationResponse Make(ImageGenerationRequest request, ImageGenerationOptions options)
- ImageGenerationResponse Generate(ImageGenerationRequest request, ImageGenerationOptions options = default)
- Task<ImageGenerationResponse> GenerateAsync(ImageGenerationRequest request, ImageGenerationOptions options = default, CancellationToken cancellationToken = default)
- virtual object GetService(Type serviceType, object serviceKey = default)
- virtual void Dispose()

### class Buitenzorg.AI.ImageGeneratorMetadata
- new ImageGeneratorMetadata(string providerName = default, Uri providerUri = default, string defaultModelId = default)
- string ProviderName { get; }
- Uri ProviderUri { get; }
- string DefaultModelId { get; }

### static class Buitenzorg.AI.Json
- static object Parse(string text)
- static string Write(object v)
- static object At(object v, params object[] path)
- static string Str(object v, params object[] path)
- static double Num(object v, double fallback, params object[] path)
- static Dictionary<string, object> Obj(params object[] kv)
- static List<object> Arr(params object[] items)

### class Buitenzorg.AI.LanguageModel
A local language model (GGUF, llama architecture).
- const string DefaultPath
- string Path { get; }
- int Layers { get; }
- int Dimension { get; }
- int Heads { get; }
- int KvHeads { get; }
- int Vocabulary { get; }
- int ContextLength { get; }
- long Parameters { get; }
- string Backend { get; }
- bool OnGpu { get; }
- bool IsSimulated { get; }
- int LastTokens { get; }
- int LastPromptTokens { get; }
- int LastMilliseconds { get; }
- double LastTokensPerSecond { get; }
- static string LastError { get; }
- static LanguageModel Load(string path = default, Accelerator accelerator = Auto)
- string Generate(string prompt, int maxTokens = 48, double temperature = 0, long seed = 0)
- Generation Begin(string prompt, int maxTokens = 48, double temperature = 0, long seed = 0)
- IEnumerable<string> Stream(string prompt, int maxTokens = 48, double temperature = 0, long seed = 0)
- int CountTokens(string text)
- void Dispose()

### class Buitenzorg.AI.LocalChatClient : ChatClientBase
The on-device language model (GGUF, /disk/STORIES.GGU by default) as an IChatClient.
- new LocalChatClient(string path = default)
- ChatClientMetadata Metadata { get; }
- override IEnumerable<ChatResponseUpdate> GetStreamingResponse(IEnumerable<ChatMessage> messages, ChatOptions options = default)
- override void Dispose()

### class Buitenzorg.AI.LocalImageGenerator : ImageGeneratorBase
The procedural scene generator (genart) as an IImageGenerator.
- ImageGeneratorMetadata Metadata { get; }

### class Buitenzorg.AI.LocalMusicGenerator : AudioGeneratorBase
A short piece of music made on the device from the words of a prompt.
- string ProviderName { get; }

### class Buitenzorg.AI.MaiImageGenerator : ImageGeneratorBase
MAI-Image (Azure AI Foundry).
- new MaiImageGenerator(string endpoint, string apiKey, string deployment)
- ImageGeneratorMetadata Metadata { get; }

### class Buitenzorg.AI.MicrosoftDecisionClient
Microsoft Decision (Azure AI Foundry).
- new MicrosoftDecisionClient(string endpoint, string apiKey, string deployment)
- string Deployment { get; }
- object LastRaw { get; }
- DecisionResponse Decide(string state, IEnumerable<DecisionQuestion> questions)
- void Dispose()

### class Buitenzorg.AI.OpenAIChatClient : ChatClientBase
Chat Completions.
- new OpenAIChatClient(string endpoint, string apiKey, string model, string providerName = "openai")
- ChatClientMetadata Metadata { get; }

### class Buitenzorg.AI.ReplicateCaptioner
Image-to-text on Replicate (salesforce/blip captioning by default).
- new ReplicateCaptioner(string apiKey, string model = "salesforce/blip")
- string Model { get; }
- ValueTuple<string, TimeSpan> Describe(byte[] png, string question = default)

### class Buitenzorg.AI.ReplicateChatClient : ChatClientBase
A language model on Replicate (official models such as meta/meta-llama-3-8b-instruct).
- new ReplicateChatClient(string apiKey, string model = "meta/meta-llama-3-8b-instruct")
- ChatClientMetadata Metadata { get; }

### class Buitenzorg.AI.ReplicateImageGenerator : ImageGeneratorBase
Text-to-image on Replicate (black-forest-labs/flux-schnell by default.
- new ReplicateImageGenerator(string apiKey, string model = "black-forest-labs/flux-schnell")
- ImageGeneratorMetadata Metadata { get; }

### class Buitenzorg.AI.ReplicateMusicGenerator : AudioGeneratorBase
Music on Replicate (meta/musicgen, "stereo-melody-large" by default.
- new ReplicateMusicGenerator(string apiKey, string model = "meta/musicgen")
- string ProviderName { get; }

### class Buitenzorg.AI.TextContent : AIContent
- new TextContent(string text)
- string Text { get; set; }

### class Buitenzorg.AI.UriContent : AIContent
Content somewhere else (a URL a cloud service returned).
- new UriContent(string uri, string mediaType)
- string Uri { get; }
- string MediaType { get; }

### class Buitenzorg.AI.UsageDetails
- long? InputTokenCount { get; set; }
- long? OutputTokenCount { get; set; }
- long? TotalTokenCount { get; set; }

### static class Buitenzorg.AI.Vision
Computer vision on pictures held as int[] of 0xAARRGGBB (the format of Window.Blit and Buitenzorg.Media.Picture), done by the host on the device and in C# elsewhere.
- static int[] Edges(int[] argb, int width, int height)
- static int[] Grayscale(int[] argb, int width, int height)
- static int[] Histogram(int[] argb, int bins = 16)
- static int Sharpness(int[] argb, int width, int height)

### class Buitenzorg.App.AppPackage
One installed app.
- string Name
- string Title
- string Version
- string Category
- long Size
- long DataSize
- string Permissions
- bool IsSystem
- bool IsPreloaded
- bool IsFromFile
- bool IsRunning
- string Kind
- string Icon
- string Author
- bool CanRemove { get; }

### static class Buitenzorg.App.Audio
The sound card.
- static bool IsPresent { get; }
- static int SampleRate { get; }
- static int Volume { get; set; }
- static bool IsMuted { get; }
- static List<string> Outputs { get; }
- static List<string> OutputDetails { get; }
- static int Output { get; set; }
- static List<string> Inputs { get; }
- static List<string> InputDetails { get; }
- static int Input { get; set; }
- static ValueTuple<double, double, double, double> Levels { get; }
- static bool CanStream { get; }
- static int QueuedMs { get; }
- static int Format(int rate, int channels, int bits)
- static int Write(byte[] data, int offset, int count, int format)
- static int AppVolume(long pid = 0, int set = -1)
- static bool Beep(int hz = 880, int ms = 200)

### static class Buitenzorg.App.Clipboard
The system clipboard (text), shared with every program and the Terminal (Ctrl+V pastes there.
- static long Sequence { get; }
- static bool ContainsText { get; }
- static string GetText()
- static bool SetText(string text)

### static class Buitenzorg.App.Colors
Colors as 0xRRGGBB.
- const int Black
- const int White
- const int Red
- const int Green
- const int Blue
- const int Yellow
- const int Gray
- const int Leaf
- const int Forest
- static int Rgb(int r, int g, int b)

### class Buitenzorg.App.DeviceInfo
A snapshot of the device (see Current).
- int Generation
- int Class
- int Layout
- int Width
- int Height
- int WidthMm
- int HeightMm
- int SafeTop
- int SafeRight
- int SafeBottom
- int SafeLeft
- int Rotation
- int Inputs
- int Flags
- int Battery
- int Brightness
- int Dpi
- int DiagonalTenths
- const int Desktop
- const int Tablet
- const int Phone
- const int Tv
- const int Watch
- const int Hmi
- const int LayoutDesktop
- const int LayoutTablet
- const int LayoutSaku
- const int LayoutTaman
- const int LayoutKiosk
- const int LayoutUbin
- const int LayoutPda
- const int LayoutHub
- const int LayoutCards
- const int LayoutTv
- const int LayoutWatch
- const int InputKeyboard
- const int InputPointer
- const int InputTouch
- const int InputRemote
- const int InputGamepad
- const int InputPen
- bool IsRound { get; }
- bool HasBattery { get; }
- bool IsCharging { get; }
- bool BatterySimulated { get; }
- bool IsPortrait { get; }
- bool IsHandheld { get; }
- bool ScreenOff { get; }
- bool LargeTargets { get; }
- bool HasTouch { get; }
- bool HasKeyboard { get; }
- bool IsTv { get; }
- bool IsWatch { get; }
- bool IsPhone { get; }
- bool IsKiosk { get; }
- ValueTuple<int, int, int, int> SafeRect { get; }
- string ClassName { get; }
- static bool IsSimulated { get; }
- static DeviceInfo Current { get; }
- static void Simulate(int cls, int width, int height, bool round = false, int battery = -1)
- static void ResetSimulation()

### class Buitenzorg.App.DiskInfo
- string Name
- string Model
- long Sectors
- string Table
- bool IsOwn
- bool IsRemovable
- string Broken
- List<DiskPartition> Parts
- long Bytes { get; }

### class Buitenzorg.App.DiskPartition
- int Slot
- long Start
- long Sectors
- string Use
- string Name
- string FileSystem
- string Label
- string Mount
- string Os
- long FreeBytes
- bool IsRunning
- bool IsFree { get; }
- long Bytes { get; }
- long End { get; }
- DiskPartition Copy()

### static class Buitenzorg.App.Disks
- static string Simulated
- static List<DiskInfo> List()
- static List<DiskInfo> Parse(string text)
- static string SizeText(long bytes, char comma = ,)
- static ValueTuple<bool, bool, long> InstallInfo()
- static string StartInstall(string plan)
- static InstallStatus Status()
- static InstallStatus ParseStatus(string text)

### static class Buitenzorg.App.Display
The display's refresh.
- static double RefreshHz { get; }
- static long WaitVsync()

### class Buitenzorg.App.FileEntry
An entry of a directory listing.
- new FileEntry(string name, string path, bool isDirectory)
- string Name { get; }
- string Path { get; }
- bool IsDirectory { get; }

### class Buitenzorg.App.FileInfoData
Size, kind and last change of a file or folder (String)).
- new FileInfoData(string path, long size, bool dir, DateTime? modified)
- string Path { get; }
- string Name { get; }
- long Size { get; }
- bool IsDirectory { get; }
- DateTime? Modified { get; }

### static class Buitenzorg.App.Files
The virtual file system.
- static string ScratchDirectory { get; }
- static List<FileEntry> List(string path)
- static bool CreateDirectory(string path)
- static bool Delete(string path)
- static bool Move(string from, string to)
- static bool Copy(string from, string to)
- static FileInfoData GetInfo(string path)
- static bool IsValidName(string name)
- static string ReadAllText(string path)
- static byte[] ReadAllBytes(string path)
- static long Size(string path)
- static bool WriteAllText(string path, string text)
- static bool WriteAllBytes(string path, byte[] data)
- static bool AppendAllBytes(string path, byte[] data, int offset, int count)
- static bool AppendAllBytes(string path, byte[] data)

### class Buitenzorg.App.InstallStatus
How far an installation is.
- string State
- string Step
- int PerMille
- long Done
- long Total
- string Text
- List<string> Notes

### class Buitenzorg.App.IoInterface
One I/O interface (network, Wi-Fi, speaker, microphone, USB disks, serial).
- new IoInterface(string Name, bool On, string Description)
- string Name { get; set; }
- bool On { get; set; }
- string Description { get; set; }

### static class Buitenzorg.App.IoInterfaces
I/O interfaces the user can switch off.
- static List<IoInterface> List()
- static ShellResult Set(string name, bool on)

### static class Buitenzorg.App.Keyboard
The keyboard (keys reach the app whose window has the focus).
- const char Escape
- static char Read()

### class Buitenzorg.App.MouseSettings
Relative mouse settings.
- int Speed
- bool Accel
- bool SwapButtons
- bool NaturalScroll
- static int SpeedPercent(int speed)
- static MouseSettings Read()
- void Save()
- void Reset()

### static class Buitenzorg.App.Notifications
Desktop notifications.
- static List<string> Posted
- static int Show(string title, string body = "")
- static int Show(string title, string body, bool urgent)

### class Buitenzorg.App.PackageArchive
A look into a .bzpkg without unpacking it.
- new PackageArchive(Func<long, int, byte[]> read)
- Dictionary<string, string> Manifest
- List<ValueTuple<string, long, int>> Files
- string this[string key] { get; }
- byte[] Read(string name)

### class Buitenzorg.App.PackageFile
What is in a .bzpkg file and whether it can be installed here (`bz info FILE --raw`).
- string Path
- string Name
- string Version
- string Title
- string Kind
- string Category
- string Author
- string License
- string Description
- string What
- string[] Permissions
- string Processors
- string Entry
- int Files
- long Size
- string MadeFor
- string Signer
- bool IsTrusted
- string Installed
- string Order
- string Refusal
- string Error
- byte[] Icon
- bool CanInstall { get; }
- static PackageFile Read(string path)

### class Buitenzorg.App.PackageMember
One file of a package.
- new PackageMember(string name, byte[] data)
- string Name { get; }
- byte[] Data { get; }

### static class Buitenzorg.App.PackageProject
Which files of a project belong in its package.
- const string ManifestFile
- static PackageSpec Open(string dir)
- static string Find(string dir, string name)
- static List<ValueTuple<string, string>> Walk(string dir, bool sources)
- static void AddIcon(PackageSpec s, string dir)
- static bool HasPackageFolder(string dir)
- static void AddPackageFolder(PackageSpec s, string dir)
- static string MainFile(PackageSpec s, string dir)
- static void AddScripts(PackageSpec s, string dir, string main)
- static void AddAssets(PackageSpec s, string dir)
- static void AddDotNet(PackageSpec s, string outDir, string program, bool onlyBuilt)

### static class Buitenzorg.App.Packages
- static List<AppPackage> List()
- static AppPackage Find(string name)
- static RemoveResult Install(string path)
- static void Start(AppPackage p)
- static string Explain(string permission)
- static bool IsStrong(string permission)
- static RemoveResult Remove(string name, bool deleteData)
- static string SizeText(long bytes)

### class Buitenzorg.App.PackageSpec
What goes into a package.
- string Name
- string Version
- string Title
- string Kind
- string Category
- string Entry
- string Icon
- string Author
- string License
- string Description
- string Depends
- string Language
- List<string> Permissions
- List<string> FormFactors
- List<string> Inputs
- List<PackageMember> Files
- static string[] Arches
- static string[] EntryTypes
- static bool English
- const int MaxFiles
- const int MaxBytes
- const int MaxIconBytes
- const int MaxIconSide
- string Home { get; }
- static PackageSpec FromManifest(string json)
- static string NameFrom(string text)
- static bool IsName(string n)
- static string MemberName(string path)
- static bool IsMemberPath(string path)
- static string ArchOf(byte[] d)
- void Add(string path, byte[] data)
- void SetIcon(byte[] png)
- byte[] Build()
- string Summary(long bytes)

### class Buitenzorg.App.PackingException : Exception
A project that cannot be packed, and what to do about it.
- new PackingException(string message)

### static class Buitenzorg.App.Pictures2D
- static bool TryPresent(object image, int window, int x, int y)
- static bool SizeOfSurface(object image, out int width, out int height)
- static bool TryRaw(object image, out int[] pixels, out int width, out int height)
- static int[] ToRgb(object image, out int width, out int height)

### class Buitenzorg.App.PrinterInfo
One attached USB printer reported by the kernel (printer --raw).
- int Index
- string Name
- string UsbId
- string Driver
- string StatusCode
- string StatusText
- string DeviceId

### static class Buitenzorg.App.Printers
USB printer discovery and printing actions (printer / print).
- static List<PrinterInfo> List()
- static ValueTuple<bool, string> PrintTest(int index = 0, bool mono = false)
- static ValueTuple<bool, string> PrintFile(string path, int index = 0, bool mono = false)
- static ValueTuple<bool, string> Reset(int index = 0)

### static class Buitenzorg.App.Processes
- static List<ProcessInfo> List()
- static List<ProcessInfo> ListDetailed()
- static bool Kill(long pid)

### class Buitenzorg.App.ProcessInfo
A process or kernel task (PROC_LIST).
- new ProcessInfo(long pid, string name, int state, long cpu, bool app)
- long Pid { get; }
- string Name { get; }
- int State { get; }
- long CpuTicks { get; }
- bool IsApp { get; }
- int Threads { get; set; }
- long MemoryKiB { get; set; }
- long StartedMs { get; set; }
- string StateText { get; }

### static class Buitenzorg.App.Programs
Other programs.
- static long Start(string path, string args = "")
- static long WaitForExit(long pid)
- static string Quote(string argument)
- static long Follow(long pid, Action<string> line, Func<string, ShellResult> log = default)
- static long PidIn(string line)

### static class Buitenzorg.App.Region
- static List<string> TimeZones { get; }
- static List<string> TimeZoneDescriptions { get; }
- static List<string> Languages { get; }
- static int TimeZone { get; set; }
- static int Language { get; set; }
- static bool Use24Hour { get; set; }
- static DateTime LocalTime { get; set; }
- static string FormatTime(DateTime t, bool seconds = false)
- static string FormatDate(DateTime t)

### static class Buitenzorg.App.RemoteDesktop
Remote desktop.
- static RemoteStatus Status()
- static ShellResult Switch(string which, bool on)
- static ShellResult SetVncPassword(string password)

### class Buitenzorg.App.RemoteStatus
The remote-desktop servers' state.
- new RemoteStatus(bool Vnc, int VncPort, bool VncHasPassword, bool Rdp, int RdpPort, bool Running, int Viewers)
- bool Vnc { get; set; }
- int VncPort { get; set; }
- bool VncHasPassword { get; set; }
- bool Rdp { get; set; }
- int RdpPort { get; set; }
- bool Running { get; set; }
- int Viewers { get; set; }

### class Buitenzorg.App.RemoveResult
What removing an app did, or why it did not.
- bool Ok
- string Message
- bool StoppedPrograms
- bool DataDeleted

### static class Buitenzorg.App.Screen
The display.
- static int Width { get; }
- static int Height { get; }

### class Buitenzorg.App.ServiceInfo
One system service (layanan --raw).
- new ServiceInfo(string name, string state, string kind, string detail)
- string Name { get; }
- string State { get; }
- string Kind { get; }
- string Detail { get; }
- string StateText { get; }
- string KindText { get; }
- bool CanSwitch { get; }

### static class Buitenzorg.App.Services
The system's services.
- static string[] Switchable
- static List<ServiceInfo> List()
- static ShellResult Switch(string name, bool on)

### static class Buitenzorg.App.Session
The session the app runs in.
- static bool IsInteractive { get; }
- static void KeepAwake(bool on)

### static class Buitenzorg.App.Settings
The desktop's settings (what the shell's theme / bg / saver / anim / cursor change).
- const int ThemeKey
- const int WallpaperKey
- const int ScreensaverKey
- const int ScreensaverDelayKey
- const int AnimationsKey
- const int LargeCursorKey
- const int TimeZoneKey
- const int LanguageKey
- const int Clock24HourKey
- const int ClockKey
- const int UiFontKey
- const int MonoFontKey
- const int ResolutionKey
- const int UiScaleKey
- const int IconPackKey
- const int DeviceProfileKey
- const int OrientationKey
- const int OskKey
- const int ShellModeKey
- const int ShellPackKey
- const int DeviceClassKey
- const int BrightnessKey
- const int ScreenTimeoutKey
- const int OverscanKey
- const int WatchFaceKey
- const int TouchModeKey
- const int OskHandKey
- const int AudioOutputKey
- const int AudioInputKey
- const int Desktop
- const int Tablet
- const int Phone
- const int Tv
- const int Watch
- const int Hmi
- static bool IsSimulated { get; }
- static int Theme { get; set; }
- static int Wallpaper { get; set; }
- static int Screensaver { get; set; }
- static int ScreensaverDelaySeconds { get; set; }
- static bool Animations { get; set; }
- static bool LargeCursor { get; set; }
- static int UiFont { get; set; }
- static int MonoFont { get; set; }
- static int Resolution { get; set; }
- static int UiScale { get; set; }
- static int IconPack { get; set; }
- static int DeviceProfile { get; set; }
- static int Orientation { get; set; }
- static int OnScreenKeyboard { get; set; }
- static int ShellMode { get; set; }
- static int ShellPack { get; set; }
- static int DeviceClass { get; }
- static bool IsHandheld { get; }
- static int Brightness { get; set; }
- static int ScreenTimeout { get; set; }
- static int Overscan { get; set; }
- static int WatchFace { get; set; }
- static bool LargeTouchTargets { get; set; }
- static int OskHand { get; set; }
- static int Get(int key)
- static bool Set(int key, int value)
- static List<string> Choices(int key, bool descriptions = false)
- static void SimulateDeviceClass(int c)

### static class Buitenzorg.App.Shell
The built-in shell (what the Terminal runs).
- static bool IsAvailable { get; }
- static ShellResult Run(string line)
- static bool RunToEnd(string line, Action<string> say)

### class Buitenzorg.App.ShellResult
The result of String).
- new ShellResult(bool ok, string output)
- bool Ok { get; }
- string Output { get; }
- string[] Lines { get; }

### static class Buitenzorg.App.StartupApps
Apps started after the desktop appears, one at a time (never on the way to the first frame).
- static List<string> List()
- static bool Contains(string name)
- static ShellResult Set(string name, bool on)

### static class Buitenzorg.App.SystemInfo
Live system figures (SYS_STAT).
- static long UptimeSeconds { get; }
- static long UptimeTicks { get; }
- static long TickRate { get; }
- static long KernelHeapUsed { get; }
- static long KernelHeapTotal { get; }
- static long TaskCount { get; }
- static long MemoryMiB { get; }

### class Buitenzorg.App.Terminal
A terminal with a shell in it.
- int Id { get; }
- int Width { get; }
- int Height { get; }
- long Generation { get; }
- int Columns { get; }
- int Rows { get; }
- int CellHeight { get; }
- int FontPx { get; }
- TerminalFlags Flags { get; }
- int LastStatus { get; }
- string Title { get; }
- string Selection { get; }
- string Folder { get; }
- string Text { get; }
- string Link { get; }
- static Terminal Open(int width, int height, int fontPx = 0)
- void Resize(int width, int height)
- void Key(char key, int modifiers)
- TerminalAsk Pointer(int kind, int button, int x, int y, int modifiers)
- void Wheel(int notches, int x, int y, int modifiers)
- void Paste()
- void Paste(string text)
- void Run(string line)
- bool Copy()
- void SelectAll()
- void SelectNothing()
- void Scroll(int rows)
- void Clear()
- void Focus(bool on)
- void Dispose()

### enum Buitenzorg.App.TerminalAsk
What a click asked the app for.
None, Copied, Pasted, OpenLink

### enum Buitenzorg.App.TerminalFlags
What a terminal is doing.
None, Busy, Selected, Alternate, Mouse, Ended, Bell

### class Buitenzorg.App.TerminalScheme
A colour scheme of the terminal.
- new TerminalScheme(string Name, int Text, int Background, int Cursor, int Selection, int[] Colors)
- string Name { get; set; }
- int Text { get; set; }
- int Background { get; set; }
- int Cursor { get; set; }
- int Selection { get; set; }
- int[] Colors { get; set; }

### class Buitenzorg.App.TerminalStyle
How every terminal looks (shell terminal, /disk/TERMINAL.CFG).
- string Scheme
- int FontPx
- int LineHeight
- int Padding
- int Opacity
- string Cursor
- bool Blink
- bool Bright
- List<TerminalScheme> Schemes
- static string Last { get; }
- static TerminalStyle Load()
- static string Set(string what, string value)

### class Buitenzorg.App.TouchPadSettings
The precision touch pad of a laptop, if there is one (shell touchpad).
- string Name
- bool Enabled
- bool TapToClick
- bool TapDrag
- bool Accel
- bool Natural
- int Speed
- static TouchPadSettings Read()
- void Save()
- void Reset()

### class Buitenzorg.App.UserAccount
One account.
- new UserAccount(string name, bool admin, string avatar)
- string Name { get; }
- bool IsAdministrator { get; }
- string Avatar { get; }

### static class Buitenzorg.App.Users
The system's user accounts.
- static string[] Avatars
- const string DefaultAdministrator
- static bool IsSimulated { get; }
- static List<UserAccount> List()
- static bool Verify(string name, string password)
- static bool Add(string admin, string adminPassword, string name, string password, bool administrator)
- static bool Remove(string admin, string adminPassword, string name)
- static bool ChangePassword(string name, string current, string next)
- static bool ResetPassword(string admin, string adminPassword, string name, string next)
- static bool SetAvatar(string who, string password, string name, string path)
- static bool IsValidName(string n)
- static bool IsValidPassword(string p)

### class Buitenzorg.App.Window
A window on the Buitenzorg desktop.
- new Window(string title, int width, int height)
- int Id { get; }
- int Width { get; }
- int Height { get; }
- void Clear(int color)
- void FillRect(int x, int y, int w, int h, int color)
- void DrawRect(int x, int y, int w, int h, int color)
- void DrawLine(int x0, int y0, int x1, int y1, int color)
- void DrawEllipse(int x, int y, int w, int h, int color)
- void FillEllipse(int x, int y, int w, int h, int color)
- void DrawText(int x, int y, string text, int color)
- void Blit(int x, int y, int w, int h, int[] pixels)
- void DrawImage(object image, int x, int y)
- void Present()
- ValueTuple<int, int> SetFullscreen(bool on)

### static class Buitenzorg.Devices.Board
Board information and built-in sensors.
- const int ClockArm
- const int ClockCore
- const int ClockV3d
- const int ClockEmmc2
- static bool IsAvailable { get; }
- static bool IsSimulated { get; }
- static string Model { get; }
- static double Temperature { get; }
- static double MaxTemperature { get; }
- static long ArmClockHz { get; }
- static long CoreClockHz { get; }
- static ThrottleState Throttled { get; }
- static int Revision { get; }
- static long Serial { get; }
- static long MemoryBytes { get; }
- static int GpioCount { get; }
- static long ClockHz(int id)
- static double Voltage(int id = 1)

### enum Buitenzorg.Devices.BusStatus
Ok, NoAcknowledge, ClockStretch, Timeout, NotSupported

### class Buitenzorg.Devices.GpioController
GPIO pins, BCM numbering.
- static bool IsUsable(int pin)
- bool OpenPin(int pin, PinMode mode)
- bool SetPinMode(int pin, PinMode mode)
- PinMode GetPinMode(int pin)
- bool Write(int pin, PinValue value)
- bool Write(int pin, bool high)
- PinValue Read(int pin)
- bool SetPull(int pin, PullMode pull)

### class Buitenzorg.Devices.I2cDevice
A device on an I2C bus (bus 1 = header pins 3/5, SDA/SCL).
- new I2cDevice(int bus, int address)
- int Bus { get; }
- int Address { get; }
- int SpeedHz { get; set; }
- BusStatus LastStatus { get; }
- static I2cDevice Create(int bus, int address)
- bool Write(byte[] data)
- bool Read(byte[] buffer)
- bool WriteRead(byte[] write, byte[] read)
- bool WriteByte(byte value)
- int ReadByte()
- byte[] ReadRegister(byte register, int count = 1)
- static List<int> Scan(int bus)

### static class Buitenzorg.Devices.Led
The board's LEDs.
- static bool Activity(bool on)
- static bool Power(bool on)

### enum Buitenzorg.Devices.PinMode
Input, Output, Alt0, Alt1, Alt2, Alt3, Alt4, Alt5

### enum Buitenzorg.Devices.PinValue
Low, High

### enum Buitenzorg.Devices.PullMode
None, Up, Down

### class Buitenzorg.Devices.SerialPort
One of the Pi 4's extra serial ports (2.
- new SerialPort(int port, int baudRate = 115200)
- int Port { get; }
- int BaudRate { get; }
- bool IsOpen { get; }
- bool Open()
- void Close()
- void Dispose()
- int Write(byte[] data)
- int Write(string text)
- int Read(byte[] buffer)

### class Buitenzorg.Devices.SpiDevice
A device on SPI0 (chip select 0 = GPIO 8, 1 = GPIO 7.
- new SpiDevice(int bus, int chipSelect, int clockHz = 1000000, int mode = 0)
- int Bus { get; }
- int ChipSelect { get; }
- int ClockHz { get; set; }
- int Mode { get; set; }
- BusStatus LastStatus { get; }
- bool TransferFullDuplex(byte[] write, byte[] read)
- bool Write(byte[] data)

### enum Buitenzorg.Devices.ThrottleState
The firmware's throttle flags.
None, UnderVoltage, FrequencyCapped, Throttled, SoftTemperatureLimit, UnderVoltageOccurred, FrequencyCappedOccurred, ThrottledOccurred, SoftTemperatureLimitOccurred

### static class Buitenzorg.Diagnostics.Profiler
- static Dictionary<string, long[]> Totals
- static Profiler.Scope Zone(string name)
- static bool Add(string name, long ns)

### class Buitenzorg.Diagnostics.Profiler.Scope
- long ElapsedNs { get; }
- void Dispose()

### class Buitenzorg.GPU.GpuAdapter
The entry point.
- string RenderBackend { get; }
- string ComputeBackend { get; }
- bool ComputeOnGpu { get; }
- static GpuAdapter Request()
- GpuDevice RequestDevice(GpuDeviceOptions options = default)

### class Buitenzorg.GPU.GpuBindGroup
What a draw reads.
- Matrix4 Model
- Matrix4 ViewProjection
- int Color
- float Opacity
- GpuTexture Texture
- Lighting Lighting

### class Buitenzorg.GPU.GpuBuffer
A GPU buffer.
- int Size { get; }
- GpuBufferUsage Usage { get; }
- string Label { get; }
- int Length { get; }
- float[] Read()
- int[] ReadInts()
- void Dispose()

### enum Buitenzorg.GPU.GpuBufferUsage
What a buffer may be used for (flags, as WebGPU's GPUBufferUsage).
None, Vertex, Index, Storage, CopySrc, CopyDst, MapRead

### class Buitenzorg.GPU.GpuCommandBuffer
Recorded work.
- string Label { get; }
- int CommandCount { get; }

### class Buitenzorg.GPU.GpuCommandEncoder
Records passes and copies into a command buffer.
- GpuRenderPassEncoder BeginRenderPass(GpuRenderPassDescriptor d)
- GpuComputePassEncoder BeginComputePass()
- void CopyBufferToBuffer(GpuBuffer src, int srcOffset, GpuBuffer dst, int dstOffset, int count)
- GpuCommandBuffer Finish()

### class Buitenzorg.GPU.GpuComputeBindGroup
What a compute dispatch reads and writes.
- GpuBuffer A
- GpuBuffer B
- GpuBuffer Output
- int Rows
- int Cols
- int Inner
- float Alpha

### enum Buitenzorg.GPU.GpuComputeKernel
The fixed set of compute kernels (there are no shader programs).
MatVec, MatMul, Saxpy, Scale

### class Buitenzorg.GPU.GpuComputePassEncoder
- void SetPipeline(GpuComputePipeline p)
- void SetBindGroup(GpuComputeBindGroup g)
- void Dispatch()
- void End()

### class Buitenzorg.GPU.GpuComputePipeline
- GpuComputeKernel Kernel { get; }

### enum Buitenzorg.GPU.GpuCullMode
None, Back

### class Buitenzorg.GPU.GpuDevice
- GpuQueue Queue { get; }
- bool ComputeOnDevice { get; }
- GpuBuffer CreateBuffer(int size, GpuBufferUsage usage, string label = "")
- GpuBuffer CreateBuffer(float[] data, GpuBufferUsage usage, string label = "")
- GpuBuffer CreateIndexBuffer(int[] indices, string label = "")
- GpuTexture CreateTexture(int width, int height, GpuTextureUsage usage)
- GpuRenderPipeline CreateRenderPipeline(GpuRenderPipelineDescriptor d)
- GpuComputePipeline CreateComputePipeline(GpuComputeKernel kernel)
- GpuCommandEncoder CreateCommandEncoder(string label = "")
- void Dispose()

### class Buitenzorg.GPU.GpuDeviceOptions
- bool ForceDeviceCompute

### enum Buitenzorg.GPU.GpuLoadOp
Clear, Load

### class Buitenzorg.GPU.GpuQueue
- GpuStats LastSubmit
- void WriteBuffer(GpuBuffer b, int offset, float[] data)
- void WriteBuffer(GpuBuffer b, int offset, int[] data)
- void WriteTexture(GpuTexture t, int[] pixels)
- GpuStats Submit(params GpuCommandBuffer[] buffers)

### class Buitenzorg.GPU.GpuRenderPassDescriptor
- GpuTexture ColorAttachment
- GpuLoadOp LoadOp
- int ClearColor
- bool ClearDepth

### class Buitenzorg.GPU.GpuRenderPassEncoder
- void SetPipeline(GpuRenderPipeline p)
- void SetVertexBuffer(GpuBuffer b)
- void SetIndexBuffer(GpuBuffer b)
- void SetBindGroup(GpuBindGroup g)
- void Draw()
- void End()

### class Buitenzorg.GPU.GpuRenderPipeline
- GpuRenderPipelineDescriptor Descriptor { get; }

### class Buitenzorg.GPU.GpuRenderPipelineDescriptor
How a render pipeline draws (fixed-function.
- GpuShading Shading
- GpuCullMode Cull
- GpuTopology Topology
- bool DepthTest
- bool DepthWrite
- bool Blend
- int Shininess
- float Specular
- string Label

### enum Buitenzorg.GPU.GpuShading
Unlit, Lambert, Phong

### struct Buitenzorg.GPU.GpuStats
What the last submit did.
- int Draws
- int Triangles
- int Pixels
- int Dispatches
- int Copies
- int Uploads
- long ComputeMicros
- int DeviceDispatches

### class Buitenzorg.GPU.GpuTexture
A picture.
- int Width { get; }
- int Height { get; }
- GpuTextureUsage Usage { get; }
- Device3D RenderTarget { get; }
- string Backend { get; }
- int[] ReadPixels()
- int ReadPixel(int x, int y)
- bool PresentTo(int windowId, int x, int y)
- void Dispose()

### enum Buitenzorg.GPU.GpuTextureUsage
None, RenderAttachment, TextureBinding, CopySrc

### enum Buitenzorg.GPU.GpuTopology
TriangleList, Wireframe

### class Buitenzorg.Graphics3D.Device3D
A render context.
- new Device3D(int width, int height)
- DrawStats LastFrame
- int Width { get; }
- int Height { get; }
- bool IsSimulated { get; }
- bool IsGpu { get; }
- string Backend { get; }
- void Clear(int color, bool depth = true)
- void ClearSky(int zenithColor, int horizonColor, int groundColor, Vector3 sunDir, int sunColor, float sunSize, Vector3 camRight, Vector3 camUp, Vector3 camForward, float tanHalfFov, float aspect, bool depth = true)
- void SetClipPlane(bool enabled, Vector3 normal = default, float d = 0)
- bool BeginShadowPass(int mapSize, int softness, int bias1e4, Matrix4 lightViewProj)
- void EndShadowPass()
- void DisableShadows()
- Texture3D CopyToTexture(Texture3D existing = default, float rippleAmplitude = 0, float ripplePhaseRad = 0)
- void PostProcess(int flags, float exposure = 1, int toneMap = 2, float bloomThreshold = 0.78, float bloomIntensity = 0.35, float ssaoRadius = 4, float ssaoIntensity = 0.55, float vignette = 0.2, float vignetteSoftness = 0.5, float saturation = 1, float contrast = 1, float chromaticAberration = 0)
- DrawStats DrawInstanced(Mesh3D mesh, Texture3D texture, Matrix4[] models, Matrix4 viewProjection, DrawFlags flags = Lambert, int color = 16777215, float opacity = 1, int param1 = 32, float param2 = 0.5, int[] instanceColors = default)
- void SetLighting(Lighting l)
- DrawStats Draw(Mesh3D mesh, Texture3D texture, Matrix4 model, Matrix4 viewProjection, DrawFlags flags = Lambert, int color = 16777215, float opacity = 1, int shininess = 32, float specular = 0.5)
- bool PresentTo(int windowId, int x, int y)
- int ReadPixel(int x, int y)
- int[] ReadPixels()
- void Dispose()

### enum Buitenzorg.Graphics3D.DrawFlags
How a draw is shaded and blended (bz-abi gfx3d_flags).
Unlit, Lambert, Phong, Pbr, DoubleSided, Wireframe, NoDepthTest, NoDepthWrite, Blend, Additive, Toon, FilterLinear, FrontCw, ReceiveShadow, DepthBias

### struct Buitenzorg.Graphics3D.DrawStats
What one draw produced.
- int Triangles
- int Pixels

### class Buitenzorg.Graphics3D.Lighting
Ambient light, up to 16 light slots (directional/point/spot/hemisphere), fog and eye.
- int AmbientColor
- float AmbientIntensity
- Vector3 Eye
- int FogColor
- float FogStart
- float FogEnd
- List<LightSource> Lights
- const int MaxLights

### struct Buitenzorg.Graphics3D.LightSource
One light for Lighting.
- int Kind
- Vector3 Vector
- Vector3 SpotDirection
- int Color
- int GroundColor
- float Intensity
- float Range
- float InnerAngle
- float OuterAngle
- bool IsPoint { get; set; }
- static LightSource Directional(Vector3 direction, int color = 16777215, float intensity = 1)
- static LightSource Point(Vector3 position, int color = 16777215, float intensity = 1, float range = 0)
- static LightSource Spot(Vector3 position, Vector3 direction, int color = 16777215, float intensity = 1, float range = 0, float innerAngle = 0.35, float outerAngle = 0.6)
- static LightSource Hemisphere(int skyColor, int groundColor, float intensity = 0.5)

### struct Buitenzorg.Graphics3D.Matrix4
A row-major 4x4 matrix for column vectors (translation in M03, M13, M23).
- float M00
- float M01
- float M02
- float M03
- float M10
- float M11
- float M12
- float M13
- float M20
- float M21
- float M22
- float M23
- float M30
- float M31
- float M32
- float M33
- static Matrix4 Identity { get; }
- Vector3 Translation3 { get; }
- static Matrix4 Translation(Vector3 t)
- static Matrix4 Scaling(Vector3 s)
- static Matrix4 RotationX(float a)
- static Matrix4 RotationY(float a)
- static Matrix4 RotationZ(float a)
- static Matrix4 RotationYXZ(Vector3 euler)
- static Matrix4 Compose(Vector3 position, Vector3 euler, Vector3 scale)
- static Matrix4 Perspective(float fovY, float aspect, float near, float far)
- static Matrix4 Orthographic(float height, float aspect, float near, float far)
- static Matrix4 LookAt(Vector3 eye, Vector3 target, Vector3 up)
- Vector3 TransformPoint(Vector3 p)
- Vector3 TransformDirection(Vector3 d)
- Matrix4 InvertAffine()
- static Matrix4 Reflection(Vector3 normal, float d)

### class Buitenzorg.Graphics3D.Mesh3D
A vertex + index buffer.
- new Mesh3D(float[] vertices, int[] indices, int[] colors = default)
- int VertexCount { get; }
- int TriangleCount { get; }
- void Dispose()

### class Buitenzorg.Graphics3D.Texture3D
A texture of 0xAARRGGBB pixels (alpha 0 = cut out).
- new Texture3D(int width, int height, int[] pixels)
- int Width { get; }
- int Height { get; }
- void Dispose()

### struct Buitenzorg.Graphics3D.Vector3
A 3-component vector.
- new Vector3(float x, float y, float z)
- float X
- float Y
- float Z
- static Vector3 Zero { get; }
- static Vector3 One { get; }
- static Vector3 UnitX { get; }
- static Vector3 UnitY { get; }
- static Vector3 UnitZ { get; }
- static float Dot(Vector3 a, Vector3 b)
- static Vector3 Cross(Vector3 a, Vector3 b)
- float Length()
- static float Distance(Vector3 a, Vector3 b)
- static Vector3 Lerp(Vector3 a, Vector3 b, float t)
- static Vector3 Normalize(Vector3 v)

### static class Buitenzorg.IO.Compression.Archive
Archives on Buitenzorg's files.
- static string[] CreatableExtensions
- static bool IsNative { get; }
- static bool IsArchive(string path)
- static string FormatName(ArchiveFormat f)
- static void Create(string archivePath, IEnumerable<string> sources, int level = 6, ArchiveFormat format = Auto)
- static void Create(string archivePath, params string[] sources)
- static ArchiveResult Extract(string archivePath, string destination = default, bool overwrite = false)
- static IReadOnlyList<ArchiveEntry> List(string archivePath, out ArchiveFormat format)
- static IReadOnlyList<ArchiveEntry> List(string archivePath)
- static ArchiveFormat Test(string archivePath)

### class Buitenzorg.IO.Compression.ArchiveEntry
One member of an archive (ArchiveFormat@)).
- string Name { get; set; }
- long Size { get; set; }
- long CompressedSize { get; set; }
- bool IsDirectory { get; set; }
- DateTime? LastWriteTime { get; set; }
- string Method { get; set; }
- bool CanExtract { get; set; }
- string Note { get; set; }

### class Buitenzorg.IO.Compression.ArchiveException : Exception
- new ArchiveException(string message)

### enum Buitenzorg.IO.Compression.ArchiveFormat
An archive's format.
Auto, Zip, Tar, TarGz, TarXz, TarBz2, GZip, Xz, BZip2, SevenZip, Cab, Rar

### class Buitenzorg.IO.Compression.ArchiveResult
What Boolean) did.
- int Files { get; set; }
- int Folders { get; set; }
- long Bytes { get; set; }
- int Skipped { get; set; }
- int Unsupported { get; set; }

### static class Buitenzorg.IO.Compression.Compressor
gzip / xz / bzip2 on byte arrays.
- static byte[] GZip(byte[] data, int level = 6)
- static byte[] Xz(byte[] data, int level = 6)
- static byte[] Decompress(byte[] data)
- static string GZipText(string text, out byte[] packed)

### class Buitenzorg.Media.Camera
Single-owner USB webcam capture session.
- const int FmtRgb32
- const int FmtJpeg
- bool IsStreaming { get; }
- int DeviceIndex { get; }
- string Error { get; }
- static bool IsSimulated { get; }
- static CameraStatus GetStatus()
- static List<CameraDevice> List()
- bool Start(int index = 0, int mode = -1)
- void Stop()
- bool ReadFrame(out int width, out int height, out int[] pixels, out byte[] rawJpeg, out uint seq)
- static byte[] EncodeBmp24(int[] pixels, int w, int h)
- void Dispose()

### class Buitenzorg.Media.CameraDevice
One attached USB UVC webcam.
- int Index { get; set; }
- string Name { get; set; }
- string UsbId { get; set; }
- string Summary { get; set; }

### struct Buitenzorg.Media.CameraStatus
Live status word from CAMERA_OP(INFO).
- new CameraStatus(int Count, bool Active, int Format, int Width, int Height, int Seq)
- int Count { get; set; }
- bool Active { get; set; }
- int Format { get; set; }
- int Width { get; set; }
- int Height { get; set; }
- int Seq { get; set; }

### static class Buitenzorg.Media.Compressed
Compressed formats the host decodes to 16-bit PCM (FLAC).
- static int OpenStream(byte[] file, out WavInfo info)
- static int ReadStream(int stream, long offset, byte[] pcm, int count)
- static void CloseStream(int stream)
- static bool IsFlac(byte[] b)
- static bool IsMp3(byte[] b)
- static bool IsMidi(byte[] b)
- static bool IsOgg(byte[] b)
- static bool IsCompressed(byte[] b)
- static string OggTitle(byte[] b)
- static string MidiTitle(byte[] b)
- static WavInfo Decode(byte[] file, out byte[] pcm)
- static string Id3Title(byte[] b)
- static string FlacTitle(byte[] b)

### class Buitenzorg.Media.MediaPlayer
Plays one WAV at a time through the program's mixer stream.
- int LevelLeft { get; }
- int LevelRight { get; }
- PlayState State { get; }
- string Title { get; }
- WavInfo Info { get; }
- double Duration { get; }
- int Level { get; }
- double Position { get; }
- event Action Ended
- int CopyRecentSamples(short[] dst)
- bool Load(byte[] bytes, string fallbackTitle)
- bool Load(string path)
- void Play()
- void Pause()
- void Stop()
- void Seek(double seconds)
- void Pump()

### class Buitenzorg.Media.Movie
A video file read by the host (Matroska / WebM, MP4 / QuickTime).
- int Width { get; }
- int Height { get; }
- double Fps { get; }
- int FrameCount { get; }
- double Seconds { get; }
- string VideoCodec { get; }
- string AudioCodec { get; }
- int AudioRate { get; }
- int AudioChannels { get; }
- int AudioBytes { get; }
- string Title { get; }
- string Unsupported { get; }
- bool HasVideo { get; }
- static string LastError { get; }
- static bool IsMovieName(string name)
- static Movie Open(byte[] file)
- bool Frame(int index, int[] pixels, int dw, int dh)
- byte[] Sound()
- void Close()

### class Buitenzorg.Media.Picture
- int Width { get; }
- int Height { get; }
- int FrameCount { get; }
- string Format { get; }
- static string Sniff(byte[] b)
- static bool IsPictureName(string name)
- static Picture Load(string path)
- static Picture FromBytes(byte[] data)
- int Render(int frame, int[] dst, int dw, int dh, int sx, int sy, int sw, int sh, int bg1 = 2767411, int bg2 = 2240554)
- int[] Pixels(int frame = 0)
- ValueTuple<int, int> FitSize(int w, int h, bool allowUp = false)
- static int[] DecodeBmp(byte[] b, out int w, out int h)

### enum Buitenzorg.Media.PixelFilter
What Int32) can do to a picture.
Gray, Sepia, Invert, Adjust, Blur, Sharpen, Emboss, Posterize, Pixelate, Paint, Sketch, Vignette, Vintage, Halftone, Comic, Duotone

### static class Buitenzorg.Media.Pixels
- static bool IsNative { get; }
- static int[] Scale(int[] src, int sw, int sh, int sx, int sy, int srcW, int srcH, int w, int h)
- static int[] Cover(int[] src, int sw, int sh, int w, int h)
- static bool Mix(int[] dst, int w, int h, int[] a, int aw, int ax, int ay, int[] b, int bw, int bx, int by, int t)
- static bool Apply(int[] px, int w, int h, PixelFilter filter, int p0 = 0, int p1 = 0, int p2 = 0, int p3 = 0)

### enum Buitenzorg.Media.PlayState
Stopped, Playing, Paused

### class Buitenzorg.Media.Recorder
Records from the microphone (AUDIO_READ).
- const int Rate
- const int Channels
- string Error { get; }
- bool Recording { get; }
- bool Start()
- int Read(byte[] buffer)
- void Stop()
- static int Level(byte[] pcm, int count)

### static class Buitenzorg.Media.Wav
- static WavInfo Parse(byte[] b)
- static byte[] Build(short[] samples, int rate, string title = "")
- static byte[] Header(int dataBytes, int rate, int channels)

### class Buitenzorg.Media.WavInfo
- int Rate { get; set; }
- int Channels { get; set; }
- int Bits { get; set; }
- int DataOffset { get; set; }
- int DataLength { get; set; }
- string Title { get; set; }
- int FrameBytes { get; }
- double Seconds { get; }
- int Format { get; }

### class Buitenzorg.Net.CookieJar
HTTP/1.1 (one request per connection), http and https, redirects, chunked bodies.
- Func<long> Now
- static CookieJar Shared
- int Count { get; }
- void Clear()
- static long ParseDate(string s)
- bool Store(Url u, string header)
- void StoreAll(Url u, HttpResponse r)
- string Header(Url u)
- string Save()
- int Load(string text)

### static class Buitenzorg.Net.Dns
Host names to IPv4 addresses.
- static long Resolve(string host)
- static byte[] Resolve6(string host)
- static long ParseIp(string s)
- static string Format(long ip)

### class Buitenzorg.Net.HttpBodyStream
The body of an answer opened with String).
- HttpResponse Response { get; }
- long Received { get; }
- int TimeoutMs { get; set; }
- int Read(byte[] buffer, int offset, int count)
- void Close()

### class Buitenzorg.Net.HttpClient
- string UserAgent
- int TimeoutMs
- int MaxRedirects
- int MaxBody
- CookieJar Cookies
- int DownloadPiece
- HttpResponse Get(string url)
- HttpResponse Post(string url, string contentType, byte[] body)
- HttpResponse Send(string method, string url, string contentType, byte[] body)
- HttpResponse Send(string method, string url, string contentType, byte[] body, string extraHeaders)
- HttpResponse Download(string url, string path, Action<long, long> progress = default, Func<bool> cancel = default, bool resume = true)
- HttpBodyStream OpenRead(string url, string extraHeaders = "")
- static byte[] Dechunk(byte[] d)
- static byte[] Dechunk(byte[] d, int count)

### class Buitenzorg.Net.HttpResponse
- int Status
- string Reason
- List<KeyValuePair<string, string>> Headers
- byte[] Body
- string Url
- string Tls
- long Saved
- bool Cancelled
- bool Resumed
- string ContentType { get; }
- string Text { get; }
- bool Ok { get; }
- string Header(string name)

### interface Buitenzorg.Net.INetStream
A byte stream.
- int TimeoutMs { get; set; }
- void Write(byte[] data, int offset, int count)
- int Read(byte[] buffer, int offset, int count)
- void Close()

### enum Buitenzorg.Net.LinkKind
None, Wired, Wireless

### class Buitenzorg.Net.NetException : Exception
- new NetException(string message)

### static class Buitenzorg.Net.NetworkConfig
- static NetworkStatus Status()
- static NetworkStatus Parse(IEnumerable<string> lines)
- static List<WifiNetwork> Scan(out string error)
- static string Connect(string ssid, string password)
- static void Forget()
- static bool Renew()

### class Buitenzorg.Net.NetworkStatus
The network state at one moment.
- LinkKind Link
- string Mac
- string Address
- string Gateway
- string Dns
- int Prefix
- long FramesSent
- long FramesReceived
- List<string> Ipv6
- string Message
- string WifiAdapter
- bool WifiCanScan
- string SavedNetwork
- bool Connected { get; }
- string LinkText { get; }

### class Buitenzorg.Net.TcpConnection
- int TimeoutMs { get; set; }
- string RemoteHost { get; }
- long RemoteAddress { get; }
- int RemotePort { get; }
- static TcpConnection Connect(string host, int port, int timeoutMs = 10000)
- void Write(byte[] data, int offset, int count)
- void Write(string text)
- static byte[] ParseIpv6(string s)
- int Read(byte[] buffer, int offset, int count)
- int ReadAvailable(byte[] buffer, int offset, int count)
- void Close()

### class Buitenzorg.Net.TcpServer
Accepts TCP connections on a port.
- new TcpServer(int port)
- int Port { get; }
- TcpConnection Accept(int waitMs = 0)
- void Close()

### class Buitenzorg.Net.TlsConnection
TLS (HTTPS) over a TCP connection.
- int TimeoutMs { get; set; }
- string Version { get; }
- static bool AddRoot(byte[] der)
- static TlsConnection Connect(string host, int port = 443, int timeoutMs = 15000)
- void Write(byte[] data, int offset, int count)
- int Read(byte[] buffer, int offset, int count)
- void Close()

### class Buitenzorg.Net.Url
A parsed http:// or https:// address.
- string Scheme
- string Host
- string Path
- int Port
- bool Secure { get; }
- static Url Parse(string text)
- Url Resolve(string link)

### class Buitenzorg.Net.WebSocket
- bool IsOpen { get; }
- int CloseCode { get; }
- static WebSocket Over(INetStream s, bool client)
- static WebSocket Connect(string url, int timeoutMs = 10000)
- static WebSocket Accept(INetStream c, string request)
- void Send(string text)
- void Send(byte[] data)
- void Ping(byte[] payload = default)
- WebSocketMessage Receive()
- void Close(int code = 1000)
- static string AcceptKey(string key)
- static byte[] Sha1(byte[] data)

### class Buitenzorg.Net.WebSocketMessage
- bool IsText
- byte[] Data
- string Text { get; }

### class Buitenzorg.Net.WifiNetwork
A network a scan found.
- string Ssid
- int Rssi
- int Channel
- bool Secured
- int Bars { get; }

### static class Buitenzorg.Security.SecretVault
- static bool IsSimulated { get; }
- static string Get(string name)
- static string Masked(string name)
- static List<string> Names()
- static bool Set(string name, string value)
- static bool Delete(string name)

### class Buitenzorg.Security.Cryptography.AesGcm
AES-GCM with a 16- or 32-byte key and a 12-byte nonce.
- new AesGcm(byte[] key)
- byte[] Encrypt(byte[] nonce, byte[] plaintext, byte[] aad = default)
- byte[] Decrypt(byte[] nonce, byte[] ciphertext, byte[] aad = default)

### class Buitenzorg.Security.Cryptography.EcdsaP256
An ECDSA P-256 key pair (SHA-256).
- byte[] PrivateKey { get; }
- byte[] PublicKey { get; }
- static EcdsaP256 Generate()
- byte[] Sign(byte[] data)
- static bool Verify(byte[] publicKey, byte[] data, byte[] signature)

### static class Buitenzorg.Security.Cryptography.Hash
- static byte[] Compute(HashAlgorithm alg, byte[] data)
- static byte[] Sha256(byte[] data)
- static byte[] Sha256(string text)
- static byte[] Hmac(HashAlgorithm alg, byte[] key, byte[] data)
- static string ToHex(byte[] b)
- static byte[] FromHex(string s)

### enum Buitenzorg.Security.Cryptography.HashAlgorithm
Sha256, Sha384, Sha512

### static class Buitenzorg.Security.Cryptography.RootCertificates
The root certificate authorities the HTTPS client trusts (Mozilla's list).
- static int Count { get; }
- static string Name(int i)

### static class Buitenzorg.Security.Cryptography.Rsa
- static bool VerifyPkcs1Sha256(byte[] modulus, byte[] exponent, byte[] data, byte[] signature)

### static class Buitenzorg.Security.Cryptography.SecureRandom
Cryptographically strong random bytes (the kernel's RANDOM syscall).
- static byte[] Bytes(int n)

### class Buitenzorg.Text.CatalogFont
One style of a font in the catalog.
- string Name
- string Family
- string Style
- string File
- string Sha256
- string Licence
- string Url
- long Size

### static class Buitenzorg.Text.FontCatalog
- const string Directory
- const string DefaultPath
- static bool IsFree(string licence)
- static List<CatalogFont> Load(string path = default)
- static List<string> Names(List<CatalogFont> catalog)
- static List<CatalogFont> Styles(List<CatalogFont> catalog, string name)

### static class Buitenzorg.Text.FontInstaller
- static bool IsInstalled(string family)
- static string Install(string name, string catalogPath = default, bool acceptLicence = false, Action<string> log = default)
- static string Remove(string nameOrFile, string catalogPath = default)
