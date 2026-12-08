# __APPNAME__ -- a ten-foot catalogue for a TV: big cards, moved over with the remote

Created by `bz new tv-csharp`. The manifest says which devices it is for
(`formFactors=tv`) and which inputs it needs
(`input=remote, gamepad, keyboard`): `bz pack` writes both into the
package, and the App Store on a device that does not fit leaves it out.
See `docs/form-factors.md`.

Off the device `DeviceInfo.Simulate` stands in for the device, so the
self-test runs on the PC:

```
dotnet build
dotnet bin/Debug/net10.0/__NAME83__.dll --selftest
bz deploy bin/Debug/net10.0/__NAME83__.dll
```

On the device: `run __NAME83__`.
