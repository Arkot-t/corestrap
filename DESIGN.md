# Prismstrap design notes

Short rules for the app's interface (WPF), the website (`docs/`) and the logo, so changes stay consistent. They are
written in our own words, with the reason next to each rule. Many of them come from the public design-engineering
guidance in [emilkowalski/skills](https://github.com/emilkowalski/skills) (MIT, © 2026 Emil Kowalski), translated to
what applies to a Windows launcher; the examples below are the places this repository already follows them.

## Motion

| Rule | Why | Where it applies today |
| --- | --- | --- |
| Animate only what the user sees rarely. Anything done many times a day, or by keyboard, does not animate. | Repeated motion reads as delay. | Settings pages and menu navigation do not animate. |
| Entering and exiting use ease-out, never ease-in. | The first frames are the ones the eye is on; ease-in makes them slow. | Expander in `Prismstrap/UI/Style/Default.xaml` (`QuarticEase`, ease-out); site `--ease-out` curve. |
| UI motion stays under 300 ms. Dialogs and drawers may take longer. | A 200 ms response feels faster than a 400 ms one for the same result. | Expander opens in 200 ms. Site button press is 160 ms. |
| Closing is faster than opening. | Slow where the user is deciding, quick where the system is responding. | Expander closes in 140 ms. |
| Pressable things react on press (`scale(0.97)` on the site). | Confirms the click was heard. | `.button:active` in `docs/assets/style.css`. |
| Hover effects only for real pointers; touch devices skip them. | A tap otherwise leaves a stuck hover. | `@media (hover: hover) and (pointer: fine)` in the site CSS. |
| Never `transition: all`; list the exact properties. | `all` animates things nobody meant to animate. | Site CSS. |
| Reduced motion keeps fades and drops movement. | Movement is what causes discomfort. | The site's home entrance. In the app, see "Known gaps". |
| Animate `transform` and `opacity` only. | They do not force a re-layout each frame. | Site CSS (the Expander is the one measured-height exception, as accordions are). |

## Layout and text

- Nothing moves because something finished loading. Images and logos carry `width` and `height`; the site reserves the
  scrollbar's width (`scrollbar-gutter: stable`); the current page is marked with an underline, not bold, because bold
  is wider and would nudge its neighbours.
- Buttons size from their text with a `MinWidth`, never a fixed `Width`, because translations are longer than English.
- Long values (paths, host names, file names) must wrap or scroll instead of pushing the layout. On the site, `code`
  breaks anywhere and wide tables scroll inside their own box with an edge shadow showing there is more.
- Truncated text needs a way to read the full value (tooltip or detail view). Numbers, dates and amounts are never
  truncated.
- Body text stays near 65 characters per line. Large headings use slightly tighter tracking (`-0.02em`).
- Numbers that change in place use tabular figures so they do not jitter (`font-variant-numeric: tabular-nums` on the
  site; `Typography.NumeralAlignment="Tabular"` in WPF, where the font supports it).
- Touch targets on the site are at least 44 px tall.
- Check a screen with the worst realistic content, not just the demo content: the longest translation, a count of 1,
  an empty list, a very long folder path, 200 % zoom.

## Logo

- The mark is a hexagon of six triangular facets (`Branding/logo/`). It must stay readable at 16 px: the silhouette
  carries it, the facets are a bonus. Check any change at 16, 24 and 32 px, on a light and a dark background.
- Light, dark and tray variants share one geometry; only the colours differ. The tray variant has no extra detail.
- The wordmark is plain system type with tight tracking. Do not add effects.

## Known gaps

- The Windows setting "Show animations in Windows" is not read yet, so the app's few animations (Expander, a 200 ms
  fade on the launch menu) still run when it is off. Fixing it needs a runtime switch for storyboards that has to be
  tried on Windows first.
- Progress percentages in the loading dialogs do not use tabular figures yet.
- None of the WPF changes have been run on Windows; they compile, nothing more has been verified.
