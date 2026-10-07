# ATMACA Ground Station – project brief for Claude Code

## Communication
- Talk to the user (Kaan, "Adrift") in **Turkish**. Code, identifiers, comments, commit messages and UI text are in **English**.
- The user is comfortable with ABP Framework + Blazor Server. Explain non-obvious decisions briefly; do not over-explain basics.

## What we are building
ATMACA is a graduation project (Işık University, COMP4902, Group 20): a GPS-assisted, safety-focused 6-inch FPV drone
running INAV, plus this **web-based ground station**. The ground station:
1. stores and analyses INAV blackbox flight logs (map, charts, events, pass/fail metrics against success criteria),
2. records field test sessions,
3. manages versioned **safety parameter sets** and generates **INAV CLI configuration scripts** from them.

The drone is not built yet. Everything here must work **without the drone**: use the synthetic flights in `samples/`.

Authoritative requirements: `docs/RAD.pdf` – version 2.0 (October 2026, source and build in `docs/rad/`); version 1.0 is
`docs/RAD-v1.0.pdf`, and the decisions between them are in `docs/rad-deviations.md` and `docs/rad-report-changes.md`
- Use cases UC-15 … UC-25 (Section 3.2.1), scenarios SCN-06 … SCN-08
- Non-functional requirements (Section 3.3) – especially NFR-R8, R9, P5, S2, S3, E1–E5, L5 (KVKK)
- Analysis object model: Figures 4–5 and the class dictionary table
- Sequence diagrams: Figures 6–7; FlightLog state machine: Figure 11
- UI mock-ups: `docs/UI_Mockups.pdf` (clickable) and `mockups/mockups.html` (colours, spacing, layout to follow)

## Team ownership (for commit scope / review)
- Kaan Emre Evci – architecture, administration features, review
- Umut Can Ünlü – backend & database (WP4)
- Ali Yağmur Demirel – web interface & analytics views (WP5)

## Tech stack (decided)
- ABP Framework, layered **application** template, **Blazor Server** UI, LeptonX Lite theme
- EF Core + **PostgreSQL**
- Raw log files: ABP BLOB storing (file system provider), SHA-256 checksum per file (NFR-R8)
- Decoder: INAV `blackbox_decode` from https://github.com/iNavFlight/blackbox-tools (GPL-3.0). Run it as an
  **external process** – never link it into our code. Build it inside the Docker image.
- Maps: Leaflet + OpenStreetMap tiles via JS interop, with attribution “© OpenStreetMap contributors”; tile URL configurable
- Charts: uPlot (MIT) via JS interop, used consistently; downsample series for display (Blazor-ApexCharts was
  rejected: its licence is no longer open source)
- Packaging: Docker Compose (app + PostgreSQL), one-command start (NFR-K2)

Create the solution with the current ABP CLI. Check the exact flags first (`abp new --help`); intended result:
solution `Atmaca.GroundStation`, Blazor Server UI, EF Core, PostgreSQL.

## Architecture rules
1. **Two layers for log analysis** (keep them separate and independently testable):
   - `Parsing`: decoder CSV (main + `.gps.csv`) → **normalized samples** (the format in `samples/*.csv`,
     columns listed in `tools/synthlog.py` → `COLUMNS`). All knowledge of INAV column names lives here, in one
     mapping class. The real column names are **not known yet** – they must be taken from a real decoded log
     (bench log as soon as the flight controller arrives). Until then, implement an importer for the normalized CSV.
   - `Metrics`: normalized samples → events + metrics. Must match `tools/metrics_ref.py` (the executable spec).
2. Event extraction and every metric are **pure functions** over samples – no DB access – so they can be unit-tested.
3. FlightLog life cycle follows RAD Figure 11: Uploaded → Decoding → Analysing → Analyzed | AnalyzedWithWarnings | Failed;
   re-analysis allowed. A failed analysis must never change or delete existing flights (NFR-R8).
4. Store telemetry at **10 Hz normalized** in the DB (enough for maps/charts/metrics); keep the original file in BLOB storage.
5. Script generation is **deterministic** (NFR-R9) and **template-per-INAV-version** (NFR-S2). Golden-file tests per template.
6. Parameter-set edits create a **new version**; old versions are read-only (UC-23).

## Domain model (from RAD Figures 4–5)
| Entity | Key attributes | Relations |
|---|---|---|
| Pilot | Name, Type (Owner/Guest), ShgmRegistered, RegistrationDate, DataConsent | → PilotProfile, → SafetyParameterSet |
| Drone | Name, Frame, TakeoffWeight, FirmwareVersion | |
| Battery | Label, CellCount, NominalCapacity, CycleCount | |
| FlightLog (aggregate root) | FileName, UploadedAt, Checksum, Status, FirmwareVersion, FramesLostPercent, BlobName | uploaded by User; 1..* Flight |
| Flight | IndexInLog, StartTime, Duration, MaxDistance, MaxAltitude, ConsumedMah, OverallResult, Notes, Tags | Pilot 0..1, Battery 0..1, Drone 1, TestSession 0..1; owns HomePoint, Samples, Events, Metrics |
| TelemetrySample | Time, Lat, Lon, Alt, GroundSpeed, Voltage, Current, MahDrawn, FlightMode, RthReason, Failsafe, RcLinkOk, SticksCentered, GpsSats | Flight |
| FlightEvent | Time, Type (Arm, ModeChange, RthStart, FenceBreach, FenceRelease, Failsafe, LinkLost, Override, Landing, Disarm), Reason, Lat, Lon | Flight |
| PerformanceMetric | Name, Value, Unit, Threshold, Passed | Flight |
| TestSession | Date, Field, Objectives, WindSpeed, Temperature, Observer, Status (Planned/Completed/Cancelled), Notes | Flights |
| PilotProfile | Name (ATMACA-OWNER / ATMACA-GUEST), Type, AllowedModes, LockedSwitches, FenceAlwaysOn | |
| SafetyParameterSet | Name, Type (Owner/Guest), Version, CreatedBy + owned FenceRule, BatteryRthRule, ReturnSettings | previous version; ConfigurationScripts |
| FenceRule (VO) | RadiusR, AltitudeH, ReleaseMarginM, ConfirmTime | |
| BatteryRthRule (VO) | NominalCapacityC, LandingReserveR, LandingAllowanceL, ReturnCostK, ConfirmTime, WarningTime, CriticalCellVoltage | |
| ReturnSettings (VO) | RthAltitude, FenceReturnAltitude, TrackbackDistance, SlowdownAltitude, LandingSpeedHigh/Low, FailsafeMinDistance, GlobalMaxAltitude, EasyMaxSpeed, EasyMaxClimbRate | |
| ConfigurationScript | FirmwareVersion, FirstLogicSlot, Text, Hash, GeneratedAt, GeneratedBy | SafetyParameterSet, Drone |

Roles: **Administrator** (everything) and **Analyst** (flights, analysis, sessions, export). Pilots and Users pages are
Administrator-only. Define ABP permissions per feature (e.g. `GroundStation.Flights.Upload`, `GroundStation.ParameterSets.Edit`,
`GroundStation.Scripts.Generate`, `GroundStation.Pilots.Manage`).

## Validation rules for parameter sets (UC-23)
- Ranges: R 10–300 m; H 5–120 m; m 5 m … R/2; confirm time 0.5–3 s; r 15–40 %; global max altitude ≤ 120 m (SHGM)
- Cross-field: m < R; RTH altitude ≤ global max altitude; **guest sets: fence-return altitude < H − m**
- Messages name the field, the allowed range and the violated rule (NFR-U6), e.g.
  “Fence-return altitude (30 m) must be lower than H − m (20 − 10 = 10 m) for a guest set.”
- Battery threshold: T(d) = C·(1 − r) − L − k·d. “Suggest k” = median return cost over ≥ 3 analysed flights
  (`tools/metrics_ref.py → estimate_k`), otherwise keep the default and explain why.

## Metrics (executable spec: `tools/metrics_ref.py`, tests: `tools/check_truth.py`)
- SC-2 hover drift: segments with mode = EASY and sticks centred for ≥ 20 s; hold point = position at segment start;
  RMS and max horizontal distance from 2 s after the start; altitude RMS likewise. Pass: ≤ 1.5 m RMS, ≤ 3 m max, ≤ 1 m alt RMS.
- SC-6 fence: breach confirmed when distance > R for `confirm` s; response = fence-RTH start − confirmation (≤ 1 s);
  overshoot = max distance in the episode − R (≤ 15 m), vertical ≤ 5 m.
- SC-5 battery: trigger = battery-RTH start − warning time; error = mAh − T(d) at trigger (±50 mAh); remaining ≥ 20 %.
- SC-3 landing error = horizontal distance home ↔ last armed position (≤ 3 m).
- SC-4 failsafe: response = failsafe-RTH start − link loss (≤ 2 s); control regained when mode leaves RTH.
- Return cost k = charge used between end of RTH climb and start of descent / horizontal distance at end of climb.
Port `check_truth.py` to xUnit: the C# engine must reproduce every value in `samples/*.truth.json` within the same tolerances.

## INAV script generation – be careful
- Read `docs/inav-notes.md` first. Only use setting names and logic-condition IDs that are verified there or in the
  official INAV docs **for the firmware version on the drone**. Never guess syntax.
- Every script: header comment (set name, version, author, time, target INAV version, logic slot range, SHA-256),
  readable explanation per logic condition, ends with `save`.
- Verify generated scripts by pasting them into the INAV CLI (INAV SITL or the real board) before trusting a template:
  `tools/sitl_paste.py` (CLI acceptance) and `tools/sitl_hitl_check.py` (behaviour with a scripted fake simulator).
- Logic conditions number RC channels in INAV's order after the rcmap: 1 roll, 2 pitch, 3 yaw, **4 throttle**, 5+ = CH5+.
  The unit tests must check channel semantics against INAV's numbering, not against the template's own constants.

## Build order (each step ends with green tests and a short demo to the user)
1. Solution skeleton, entities, migrations, seed data matching the mock-ups (pilots kaan/elif, sets Owner – Field,
   Guest – Park, Guest – Picnic, sessions, flights). Layout and navigation like `mockups/mockups.html`.
2. Users/roles/permissions, Pilots (incl. consent + erase/anonymise for KVKK).
3. Upload flight log: BLOB storage, checksum, duplicate detection, status machine; importer for **normalized CSV**
   (decoder integration behind an interface, stubbed until real logs exist).
4. Event extraction + metric engine + xUnit port of `check_truth.py`.
5. Flight analysis page (map with path coloured by mode, home/touchdown, fence circles, events; charts with shared cursor).
6. Safety parameter sets (versioning, validation, Suggest k) + script generator with golden-file tests.
7. Test sessions + dashboard (success-criteria tiles).
8. Docker Compose (app, PostgreSQL, decoder), daily DB backup, deployment notes.
9. If time permits: compare flights, PDF/CSV export (UC-21, UC-25).

## Open items (ask the user / resolve later)
- Real `blackbox_decode` CSV column names → write the parser mapping when the first bench log exists.
- Decoder version: the image builds blackbox-tools **9.0.0** (latest release, no 9.1 release) for INAV 9.1.0 logs →
  check with the first bench log that it decodes without errors (`docs/inav-notes.md`, open items).
- ~~INAV version that will be flashed on the drone~~ → decided: **INAV 9.1.0** (stable; target GEPRCF405), script
  template `inav-9.1`. Deviations from the RAD caused by INAV 9.1 are listed in `docs/rad-deviations.md`.
- Whether logic-condition states / GVARs appear in blackbox logs (would make the RTH reason exact instead of inferred).
