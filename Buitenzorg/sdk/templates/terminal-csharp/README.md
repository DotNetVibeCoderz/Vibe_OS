# __APPNAME__

Created by `bz new terminal-csharp`: a program for the terminal with
[Spectre.Console](https://spectreconsole.net) (table, chart, menu, questions).
Any console library for .NET works the same way; guide `docs/terminal.md`.

```powershell
dotnet run                            # on the PC
bz pack .                             # one installer: __APPNAME__.bzpkg
bz deploy .                           # onto a running device (bz device connect ...)
```

On the device open the `.bzpkg` in Berkas and press *Pasang*; the program is then in
the Start menu under *Terpasang* and opens in Konsol. Without a PC: copy the folder to
the device and run `csc FOLDER --run` there.
