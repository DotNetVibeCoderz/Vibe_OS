namespace KlipLayar.Core;

public enum Lang { Id, En }

public static class I18n
{
    public static Lang Current { get; set; } = Lang.Id;
    public static bool IsEn => Current == Lang.En;
    public static string T(string id, string en) => Current == Lang.Id ? id : en;

    public static string AppTitle => "KlipLayar";
    public static string Subtitle => T("Studio Anotasi & Tangkapan Layar", "Screen Capture & Markup Studio");
    public static string Undo => T("Urung", "Undo");
    public static string Clear => T("Bersih", "Clear");
    public static string SaveKlp => T("Simpan .KLP", "Save .KLP");
    public static string ExportPng => T("Ekspor PNG", "Export PNG");
    public static string ThemeDark => T("Gelap", "Dark");
    public static string ThemeLight => T("Terang", "Light");

    public static string ToolsSec => T("ALAT ANOTASI VEKTOR", "VECTOR MARKUP TOOLS");
    public static string SceneSec => T("SUMBER KANVAS TANGKAPAN", "CAPTURE CANVAS SOURCE");
    public static string ColorSec => T("WARNA & KETEBALAN", "COLOR & STROKE");
    public static string LayersSec => T("DAFTAR ANOTASI", "ANNOTATION LAYERS");
    public static string HintDrag => T("Seret pada kanvas untuk menggambar anotasi · Klik untuk Lencana Langkah", "Drag on canvas to draw markup · Click for Step Badge");
    public static string SavedKlp => T("Proyek disimpan ke ", "Project saved to ");
    public static string ExportedPng => T("PNG diekspor ke ", "PNG exported to ");

    public static string ToolName(MarkupTool t) => t switch
    {
        MarkupTool.Arrow     => T("Panah Sorot", "Callout Arrow"),
        MarkupTool.Rect      => T("Kotak Fokus", "Focus Box"),
        MarkupTool.Ellipse   => T("Lingkaran", "Ellipse Ring"),
        MarkupTool.Highlight => T("Stabilo Neon", "Highlighter"),
        MarkupTool.Redact    => T("Sensor Privasi", "Privacy Redact"),
        MarkupTool.StepBadge => T("Lencana Nomor", "Step Badge"),
        _                    => t.ToString(),
    };

    public static string ToolShort(MarkupTool t) => t switch
    {
        MarkupTool.Arrow     => "ARR",
        MarkupTool.Rect      => "BOX",
        MarkupTool.Ellipse   => "ELP",
        MarkupTool.Highlight => "HLG",
        MarkupTool.Redact    => "RDC",
        MarkupTool.StepBadge => "123",
        _                    => "MRK",
    };

    public static string SceneName(int idx) => idx switch
    {
        0 => T("Terminal & Log Kernel", "Terminal & Kernel Log"),
        1 => T("Audit UI Dasbor", "Dashboard UI Audit"),
        _ => T("Spesifikasi Sistem", "System Spec Sheet"),
    };
}
