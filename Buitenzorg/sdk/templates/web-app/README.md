# __APPNAME__ -- a web app (HTML, CSS, JavaScript)

Created by `bz new web-app`. The page runs in Buitenzorg's browser, Peramban:
opened from Berkas it is a tab, installed from a package it has a window of its
own, without tabs or an address bar.

* `INDEX.HTM` -- the page. `ABOUT.HTM` -- a second one.
* `APP.JS` -- what the buttons do; the number is kept in `localStorage`.
* `STYLE.CSS` -- the colours of the desktop's theme *Kebun*, light and dark.

Try it on a device (`bz device connect HOST CODE` first):

```
bz deploy INDEX.HTM --no-run
bz deploy STYLE.CSS --no-run
bz deploy APP.JS --no-run
bz deploy ABOUT.HTM --no-run
bz run "run peramban /disk/INDEX.HTM"
```

Or make an installer with `bz pack .` and open the `.bzpkg` in Berkas. A page
that talks to the internet needs `"permissions": ["network"]` in `app.manifest`.
Guide: `docs/browser.md`.
