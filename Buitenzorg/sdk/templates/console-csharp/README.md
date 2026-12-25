# __APPNAME__ -- a console app in C#

Created by `bz new console-csharp`: plain .NET 10 plus `Buitenzorg.App`.

```
dotnet run -- 20          # on the PC
bz pack .                 # an installer: one .bzpkg for every processor
bz deploy .               # pack, send to the connected device, install and start
```

Opening the `.bzpkg` on Buitenzorg installs it; the app is then in the Start
menu under *Terpasang* and opens in Konsol. NuGet packages come along by
themselves. Guides: `docs/packages.md`, `docs/first-app.md`.
