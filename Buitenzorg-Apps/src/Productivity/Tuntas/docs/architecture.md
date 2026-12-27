# Arsitektur Teknis — Tuntas (`v1.0.0`)

**Tuntas** memadukan model manajemen tugas Kanban dan mesin siklus waktu Pomodoro (`Tuntas.Core`) dengan antarmuka responsif `Buitenzorg.UI` serta cincin progres melingkar `System.Drawing` (`RustBCL Skia`).

```text
src/Productivity/Tuntas/
├── Program.cs               # Deteksi bahasa OS, CLI flags, --selftest, Window.Run
├── app.manifest             # Metadata BZPK v1 (org.buitenzorg.tuntas, PRODUCTIVITY)
├── Tuntas.csproj            # net10.0 + Buitenzorg.UI + System.Drawing.Common (ExcludeWinGdiOnPublish)
├── Core/
│   ├── I18n.cs              # Kamus dwibahasa ID & EN
│   └── TaskModel.cs         # TaskBoard, Kanban CRUD/filter, state machine Pomodoro, .TNT & .MD export
└── UI/
    ├── Theme.cs             # BoardPalette + FocusRingArt (cincin progres Pomodoro Skia ter-cache)
    ├── TuntasView.cs        # TuntasWorkspace: bilah tambah cepat, 3 kolom Kanban, Studio Fokus Pomodoro
    └── TuntasApp.cs         # DispatcherTimer 1 detik, persistensi, CLI args, 20+ cek SelfTest
```
