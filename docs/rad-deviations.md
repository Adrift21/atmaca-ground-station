# Deviations from the RAD

Where the implementation does not do exactly what the RAD (docs/RAD.pdf) or the mock-ups describe, and why.
Use it to update the report or to decide on changes. Status: build steps 1–6 (October 2026).

Kinds: **Deviation** – behaves differently from the RAD · **Gap** – not implemented (yet) · **Interpretation** –
the RAD is ambiguous or silent and a choice was made · **Addition** – goes beyond the RAD.

## Air vehicle configuration (INAV 9.1 script template, UC-23/UC-24)

INAV version decided by the team: **9.1.0** (latest stable release; GEPRCF405 target available). All findings
below are verified in the INAV 9.1.0 sources and with INAV SITL 9.1.0 (`docs/inav-notes.md`).

| # | RAD | RAD says | Implementation | Kind | Why |
|---|---|---|---|---|---|
| A1 | UC-09 step 3, UC-12 step 4, UC-23 | A return climbs to the *RTH altitude*; a fence return flies at the *fence-return altitude*. | INAV 9.1 has one RTH altitude (`nav_rth_altitude`), which no logic condition can change. **Guest set:** every return (fence, battery, failsafe, RTH switch) flies at the fence-return altitude (`FIXED`); the RTH altitude of the set is not used. **Owner set:** a fence return flies at the RTH altitude (`AT_LEAST`); the fence-return altitude is not used. The editor marks the unused field. | Deviation | Firmware limit. Guest: the fence return is the main guest function and the rule "fence-return altitude < H − m" only makes sense for it. |
| A2 | UC-08 step 3, UC-11 11.0.E1, UC-12 12.1 | One-button landing: at most 2 m/s above the slowdown altitude and 1 m/s below it. | INAV 9.1 has no landing mode that a logic condition (or a switch) can select. The landing button, the critical-voltage landing and the altitude-breach descent are realised in the script: Easy mode is forced and the throttle held low, so the drone descends in place at the Easy climb-rate limit (`nav_mc_manual_climb_rate`, 2 m/s by default) all the way down; the landing detector disarms on touchdown (`nav_disarm_on_landing`). The landing speeds of the set apply to RTH landings only. | Deviation | Firmware limit; the descent rate of altitude hold depends on the throttle mid-point of the transmitter, so a 1 m/s final cannot be computed. A lower Easy climb rate (e.g. 1 m/s) meets the 1 m/s limit at the cost of slower climbs. |
| A3 | UC-08 | The one-button landing is a function of the air vehicle (base configuration). | It is part of the generated script, so that NFR-R2 / Figure 12 are arbitrated in one place: the landing button (SE) ends a fence or battery return (UC-12 12.2) and the return resumes when the landing is cancelled. | Addition | No other way to realise UC-08 in INAV 9.1 and to keep the priorities consistent. |
| A4 | UC-08 step 2, UC-11 step 2 and 11.1, UC-12 step 3, UC-13 step 4 | OSD texts ("LANDING", "RTH LOW BATT", "FENCE", "AUTO OFF", "LAND LOW VOLT") and voice announcements. | Not in the script: OSD layout and EdgeTX announcements belong to the configuration package (NFR-S1, D3.1). The script provides the logic conditions they can use (e.g. the low-battery warning LC). | Gap | Base configuration, not parameter-set dependent. |
| A5 | Figure 14, NFR-U4 | Switches SA–SF and their effects. | The RAD names no channels. The script assumes CH1–CH4 = AETR, CH6 = SB (EASY low), CH7 = SC (FENCE ON / OFF / CANCEL = low / mid / high), CH8 = SD (NAV RTH at 2000 µs), CH9 = SE (high while a landing is requested). Shown in the script and on the script page; to be checked on the bench. | Interpretation | Needed to generate logic conditions. |
| A6 | UC-01, UC-13 13.0.E1, NFR-R5 | The guest transmitter profile fixes SC to FENCE ON; CANCEL has no effect. | Additionally, a guest-set script ignores SC: fence and battery return cannot be switched off even if the owner profile is used by mistake. | Addition | Defence in depth for SC-7. |
| A7 | UC-11 11.0.E1 | Critical voltage for 5 s → land in place. | As specified (cell voltage < critical for 5 s, latched until disarm, outranks the RTH switch and CANCEL, not the failsafe), realised as in A2. A voltage of 0 (no cell count) is not taken as critical. The throttle is only held low while altitude hold is active, so a wrong mode mapping cannot stop the motors. | Interpretation | Safety guards. |
| A8 | UC-12 12.0 step 5 / 12.1 | Release inside "R − m, H − m". | Two latches: a horizontal breach (RTH) is released below R − m, an altitude breach (vertical descent, sticks ignored) below H − m. | Interpretation | Follows the steps of UC-12 literally. |
| A9 | UC-10 10.1 | After the link returns the pilot regains control by moving a stick. | While a fence descent or a critical landing centres roll and pitch, only the yaw stick counts for leaving failsafe (`failsafe_stick_threshold`). | Deviation (edge case) | RC overrides also affect the failsafe stick check. |
| A10 | UC-24 description | Header with set name, version, **date** and firmware version. | The header names the time and author of the **set version**, not the generation time; who generated the script and when is stored in the ground station. | Interpretation | NFR-R9: the same set version and firmware must give byte-identical scripts. |
| A11 | UC-24 step 7 | The GS records the script after copy/download. | Recorded when it is generated; an identical script (same set version, drone, firmware, first slot) is not recorded twice. | Interpretation | Simpler and complete. |
| A12 | Mock-up "Generated script" | INAV 8.0.x, logic slots 10–19 (8 used), `nav_manual_climb_rate`. | INAV 9.1.x, 34 logic conditions (guest) / 37 (owner). `nav_manual_climb_rate` does not exist in INAV 8.0/9.1 (CLI: "Invalid name"); the setting is `nav_mc_manual_climb_rate`. | Deviation (mock-up) | The mock-up was illustrative. |
| A13 | UC-11, NFR-R4 | Battery threshold T(d) = C(1 − r) − L − k·d. | Integer arithmetic of the Programming Framework: k·d is computed as ⌊d · 1000k / 1000⌋ mAh (error < 1 mAh). | Interpretation | Firmware calculates in integers. |

## Safety parameter sets (UC-23)

| # | RAD | RAD says | Implementation | Kind | Why |
|---|---|---|---|---|---|
| P1 | UC-23 step 4/7 | Ranges for R, H, m, r, global max. altitude and the cross-field rules. | Also ranges for every other field (inside the limits of the INAV setting each maps to) and three extra rules: H ≤ global max. altitude, landing speed low ≤ high, L < C(1 − r). | Addition | Every value must map to a valid INAV setting. |
| P2 | UC-23 23.1 | Median k over flights "with the same drone and battery type". | Battery type = same nominal capacity (the set has no cell count). The dialog lists flight, date, battery and k (the mock-up also shows RTH distance and charge, which are not stored per flight). | Interpretation | |
| P3 | UC-17, UC-23 | A pilot has a parameter set. | Pilots assigned to a set move to its new version when it is saved. | Interpretation | A pilot is assigned to the set, not to one version. |
| P4 | Mock-up "Safety Parameters" | "Guest – Picnic … draft". | No draft state: a new or copied set is stored only when it is valid (SCN-07: "stored as version 1"). | Deviation (mock-up) | The RAD defines no draft. |

## Ground station (earlier steps)

| # | RAD | RAD says | Implementation | Kind | Why |
|---|---|---|---|---|---|
| G1 | UC-16, UC-17, NFR-L5 | Users and pilots can be deleted. | Soft delete: deleted users and pilots disappear from lists and choices, but flights, logs and scripts keep showing who flew or uploaded. "Erase personal data" (KVKK) is separate and anonymises ("Pilot #n"). | Deviation | Team decision (history must stay traceable); to be justified in the report. |
| G2 | UC-19, NFR-E1 | INAV blackbox logs are decoded with `blackbox_decode`. | Not connected yet; logs are stored and end as Failed. Normalized CSV import works. | Gap | Needs a real bench log (CLAUDE.md open item). |
| G3 | NFR-E3 | Map tiles with caching. | Tiles are cached by the browser only; no server-side tile cache. | Gap | Deployment step 8. |
| G4 | UC-20 | Charts. | uPlot (MIT); CLAUDE.md suggested Blazor-ApexCharts, whose licence is no longer open source (NFR-L6). | Interpretation | Licence. |
| G5 | SC-2…SC-6 | Success criteria. | Evaluation rules: hover = longest EASY segment with centred sticks ≥ 20 s; fence metrics only for guest sets or after a fence RTH; landing error only for landings flown by the RTH; remaining capacity on every flight with a known capacity. | Interpretation | The RAD defines the metrics, not when a flight tested them. |
| G6 | UC-21, UC-25 | Compare flights, export reports. | Buttons present but disabled. | Gap | Build step 9. |
