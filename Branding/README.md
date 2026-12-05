# Branding

The Prismstrap logo is a hexagon made of six triangular facets, the colors of a split beam of light. The colors run as one
continuous spectrum (cyan, blue, violet, magenta, pink, clockwise from the top right) and are shaded as if lit from above:
the top facets are lighter, the bottom ones deeper.

| File | Use |
|---|---|
| `logo/light.svg` | on light backgrounds (documentation, website, README) |
| `logo/dark.svg` | on dark backgrounds |
| `logo/tray.svg` | small sizes: tray, taskbar, window icons (thicker gaps between facets) |
| `logo/mono.svg` | one color (`currentColor`), for print, watermarks and anywhere the spectrum is not available |

The application icon (`Prismstrap/App.ico`, `Prismstrap/Resources/IconPrismstrap.ico`) is a multi-size icon built from these files
(16, 24 and 32 px from `tray.svg`; 48 px and up from `light.svg`). The launch-menu wordmarks
(`Prismstrap/Resources/Wordmark*.png`) set "Prismstrap" in Rubik (SIL Open Font License) next to the mark.

The logo and the name are Prismstrap's own. Do not use the Roblox name or logos, or the logos of other launchers, in any of these files.

## Regenerating the assets

Everything below is generated, so a change to the colors is one edit and a rerun. Run from this folder:

```
python3 tools/generate_logo.py                          # logo/*.svg
node tools/render_assets.js ../build/frames             # PNG frames and wordmarks (needs Playwright)
python3 tools/make_ico.py ../build/frames ../Prismstrap/App.ico   # needs Pillow; copy the result to the other two .ico files
node tools/render_social.js                             # docs/assets/og.png
```

`render_assets.js` also writes `WordmarkDark.png` and `WordmarkLight.png` into the frames folder; copy them to
`Prismstrap/Resources`. `docs/assets/logo-*.svg` are copies of `logo/light.svg` and `logo/dark.svg`, and
`docs/assets/favicon.svg` is `logo/tray.svg` with the title "Prismstrap".

Check any change at 16, 24 and 32 px on light and dark backgrounds before using it. See [DESIGN.md](../DESIGN.md).
