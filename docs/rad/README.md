# RAD source (version 2.0)

`docs/RAD.pdf` is built from this folder. Version 1.0 (the LibreOffice document of October 2026) is kept as
`docs/RAD-v1.0.pdf`; Appendix A of version 2.0 lists every change, and `docs/rad-deviations.md` /
`docs/rad-report-changes.md` keep the decisions behind them.

| Path | Content |
|---|---|
| `src/*.html` | Chapters in document order (HTML fragments); the table of contents is generated |
| `src/usecases.txt`, `src/scenarios.txt` | Use cases and scenarios in a small text format (see the header of each file) |
| `rad.css` | A4 print layout |
| `figures/` | Figures 1–26 (PNG); Figures 3, 4, 9 and 10 changed in 2.0, Figures 14–25 are screens of `mockups/mockups.html` |
| `tools/` | Scripts that produced the changed figures |
| `build.js` | Builds `docs/RAD.pdf` with Microsoft Edge (two passes for the page numbers of the contents) |

## Build

Needs Node.js, Microsoft Edge and `pdftotext` (poppler) on the PATH.

```powershell
cd docs/rad
npm install
node tools/mockups_pdf.js   # only after changing mockups/mockups.html: screens of Figures 14–25 and docs/UI_Mockups.pdf
node build.js               # docs/RAD.pdf; prints the number of pages (limit: 50)
```

## Figures changed in version 2.0

| Figure | Change | Script |
|---|---|---|
| 3 | Actor "E-mail Server" for UC-15 15.2 | `tools/fig03_email_actor.py <figure 3 of 1.0> figures/fig03-uc-ground-station.png` |
| 4 | Redrawn: TestObjective, recorder, evaluated-with set, synthetic flag | `python tools/fig04_object_model.py out.svg` + `node tools/render_svg.js out.svg figures/fig04-object-model-flights.png` |
| 9 | Step 8: "fly home at ≥ fence-return altitude" | `tools/retext.py` |
| 10 | Landing: "do / descend vertically" | `tools/retext.py` |
| 14, 17, 22, 23 | Mock-ups updated (channels, dashboard, guest climb 1 m/s, INAV 9.1 script) | `tools/mockups_pdf.js` |

The figures of version 1.0 were extracted from `docs/RAD-v1.0.pdf` with `pdfimages -png`.
