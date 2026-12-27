# __APPNAME__ -- a notes web app

Created by `bz new notes-web`: write, find, change and remove notes, in HTML,
CSS and JavaScript. Installed from a package the page has a window of its own;
its notes are kept in `localStorage`, in the app's folder on `/disk/APPDATA`.

* `INDEX.HTM` -- the form, the list and a `<template>` for one note.
* `APP.JS` -- the list is one JSON value; `render` draws what the search finds.
* `STYLE.CSS` -- the colours of the desktop's theme *Kebun*, light and dark.

Try it on a device (`bz device connect HOST CODE` first):

```
bz deploy INDEX.HTM --no-run
bz deploy STYLE.CSS --no-run
bz deploy APP.JS --no-run
bz run "run peramban /disk/INDEX.HTM"
```

Or make an installer with `bz pack .` and open the `.bzpkg` in Berkas.
Guide: `docs/browser.md`.
