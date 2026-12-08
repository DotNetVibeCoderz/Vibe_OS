# __APPNAME__ -- a self-service kiosk screen: big buttons, and back to the start screen when nobody touches it

Created by `bz new kiosk-csharp`. The manifest says which devices it is for
(`formFactors=hmi, tablet`) and which inputs it needs
(`input=touch`): `bz pack` writes both into the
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
