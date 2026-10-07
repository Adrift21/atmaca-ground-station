# INAV facts verified so far (October 2026)

The drone flies **INAV 9.1.0**. The section "INAV 9.1 – verified for the script template" below was checked in the INAV
9.1.0 sources and in SITL and is the reference; where the early notes above it say something else, the 9.1 section
applies. Verify again against the sources of the exact INAV version flashed on the drone before using anything here in
a template.

## Open items
- **Decoder version (check with the first bench log).** The Docker image builds `blackbox_decode` from blackbox-tools
  **9.0.0**, the latest release (January 2026); there is no 9.1 release of blackbox-tools, while the drone runs INAV
  **9.1.0**. With the first bench log, check that 9.0.0 decodes it without errors: no "unsupported" or header messages,
  frames decoded without a large loss, the firmware 9.1.0 read from the header, plausible values in the main CSV and a
  GPS CSV produced. If it fails, build blackbox-tools from a newer commit (or a new release) and note the version here
  and in the Dockerfile.
- **Column names of the decoder CSV**: still unknown; the parser mapping is written from the first bench log
  (CLAUDE.md open item).
- **Logic-condition states / GVARs in the blackbox log**: would make the RTH reason exact instead of inferred.
- **Blackbox data rate**: measure on the bench how many MB one minute uses at the chosen logging rate (16 MB flash).

## Flight controller target
- Board: GEPRC TAKER F405 BLS 60A V2 stack – STM32F405, ICM42688-P gyro, BMP280 barometer, **16 MB onboard blackbox
  flash**, 6 UARTs, firmware target name **GEPRCF405** (GEPRC product page).
- INAV has a `GEPRCF405` target (src/main/target/GEPRCF405): ICM426xx driver (covers ICM-42688-P), BMP280 baro,
  SPI flash via the M25P16 driver (which includes Winbond W25Q128 = 16 MB) and
  `ENABLE_BLACKBOX_LOGGING_ON_SPIFLASH_BY_DEFAULT`. The target was contributed for GEPRC's F405 boards; confirm on the bench
  that gyro, baro and flash are detected (Configurator → Setup / Blackbox tabs).

## Programming Framework (logic conditions)
**Superseded** by the section "INAV 9.1 – verified for the script template" below (CLI line format, operations,
operand types and flight operands). The list that stood here came from the first notes of the project and had the
**operand types wrong**: 5 = GVAR / PID and 6 = Waypoints, while INAV 9.1.0 (`logic_condition.h`, tag 9.1.0) has
5 = GVAR, 6 = programming PID and 7 = waypoints (the INAV documentation table has the same error). Its operations
(13 sticky, 18 set GVAR, 22 override arming safety, 38 override RC channel) and flight operands (1 home distance,
4 Vbat, 7 mAh drawn, 8 GPS sats, 12 altitude, 17 is armed, 22 is RTH, 24 is failsafe) match the 9.1.0 source. The list
was removed so that the wrong numbers cannot be used again.

## Early notes from the INAV documentation (before 9.1 was chosen; see the 9.1 section)

### Failsafe
Source: https://github.com/iNavFlight/inav/blob/master/docs/Failsafe.md
- `failsafe_procedure` = DROP | LAND | RTH | NONE  → ATMACA uses RTH (never DROP)
- `failsafe_delay` (guard time), `failsafe_recovery_delay`, `failsafe_stick_threshold`
- `failsafe_min_distance` + `failsafe_min_distance_procedure` (e.g. LAND when close to home)

### Return to home
Source: https://github.com/iNavFlight/inav/wiki/Navigation-Mode:-Return-to-Home
- `nav_rth_altitude` (cm), `nav_rth_alt_mode`, `nav_rth_climb_first`
- `nav_rth_trackback_mode` = OFF | ON | FS, `nav_rth_trackback_distance` (max 2000 m)
- `nav_disarm_on_landing`, `nav_land_detect_sensitivity`
- Default behaviour: closer than 5 m from home → lands immediately

### INAV 8 notes
Source: https://github.com/iNavFlight/inav/releases/tag/8.0.0
- Geozones (inclusive/exclusive zones; actions AVOID, POS_HOLD, RTH, NONE) – fallback for the guest fence (RAD risk R4)
- DJI O4: `enable_broken_o4_workaround` setting mentioned in the release notes

### Blackbox
- Decoder: https://github.com/iNavFlight/blackbox-tools (`blackbox_decode`, outputs CSV + GPS CSV/GPX, `--merge-gps`, `--index`);
  release 9.0.0 is used (see Open items).
- 16 MB fills up faster at high logging rates: download and erase the flash after every session.

## INAV 9.1 – verified for the script template `inav-9.1` (October 2026)
Sources: tag `9.1.0` of https://github.com/iNavFlight/inav (`src/main/fc/settings.yaml`,
`src/main/programming/logic_condition.h/.c`, `src/main/fc/cli.c`, `src/main/fc/fc_core.c`) and INAV SITL 9.1.0
(from INAV Configurator 9.1.1). Latest stable release at that time: 9.1.0 (9.0.1 before it, 10.0.0 in RC).
GEPRCF405 is a target of 8.0.1, 9.0.1, 9.1.0 and 10.0.0-rc2 (`inav_9.1.0_GEPRCF405.hex`).

- **CLI input**: at most 64 characters per line (`cliBuffer[64]`); further characters and everything outside
  printable ASCII are dropped silently. Everything from `#` is a comment. → script lines are ASCII, ≤ 63 characters,
  comments on lines of their own.
- `logic <i> <enabled> <activator> <op> <A type> <A value> <B type> <B value> <flags>`: i 0–63
  (`MAX_LOGIC_CONDITIONS` 64), activator −1 … 63, values ±1 000 000, flags 0–255.
- Operand types (source enum; **the documentation table numbers them wrongly**): 0 value, 1 RC channel (1-based),
  2 flight, 3 flight mode, 4 logic condition, 5 GVAR, 6 programming PID, 7 waypoints.
- **RC channel numbers in logic conditions (operand type 1 and op 38) are INAV's channel order after the rcmap**, not
  the receiver order: 1 roll, 2 pitch, 3 yaw, 4 throttle, 5+ = AUX1+ = receiver CH5+ (`rc_controls.h` `rc_alias`;
  `logic_condition.c` uses `rxGetChannelValue(operand - 1)` and `rcChannelOverrides[operandA - 1]`; `rx.c` fills
  `rcChannels[]` through `rcmap`, default `{0, 1, 3, 2}` = AETR). With AETR the throttle stick is receiver CH3 but
  **LC channel 4**; LC channel 3 is the yaw stick. The Configurator's Receiver tab and `MSP_RC` use the same order.
  (The first template overrode channel 3 for the throttle and therefore held the yaw stick – found in SITL.)
- Operations used: 2 `>`, 3 `<`, 4 low (< 1333), 6 high (> 1666), 7 AND, 8 OR, 12 NOT, 13 sticky (A sets, B resets,
  A wins), 14 add, 16 multiply, 17 divide (integer; B = 0 returns A), 38 override RC channel (A = channel, B = µs),
  48 delay (true once A has been true for B ms; reset when A is false).
- Flight operands used: 1 home distance [m], 5 average cell voltage [0.01 V] (`getBatteryAverageCellVoltage`;
  the header comment "V / 10" is wrong; 0 without a detected cell count), 7 mAh drawn, 12 altitude above home [cm],
  17 "is armed", 19 "is altitude control" (navigation state has `NAV_CTL_ALT`: altitude hold, position hold, RTH …),
  24 "is failsafe" (`failsafePhase() != FAILSAFE_IDLE`, logic_condition.c: true from the RC loss through failsafe
  RTH/landing until the pilot has taken over or the drone is disarmed).
- RC overrides (op 38) act through `rxGetChannelValue()` (`rx.c`), which the flight modes (`rc_modes.c`), the
  throttle and stick handling (`rc_controls.c`), the landing detector and the failsafe stick check use. So an
  override of the mode switch selects a mode, and an override of the throttle is a climb-rate command in altitude
  hold (`navigation_multicopter.c`: full low stick = −`nav_mc_manual_climb_rate`; the rate in between depends on
  the throttle mid-point / hover throttle, so it cannot be predicted by the ground station).
- Landing detector (`navigation.c`, `navigation_multicopter.c`): also active in non-autonomous modes while the
  throttle stick is low; on touchdown it disarms if `nav_disarm_on_landing` is ON (not during failsafe).
- **Failsafe** (`failsafe.c` `failsafeUpdateState`): after the guard time the procedure starts (RTH, or LAND within
  `failsafe_min_distance`). It ends when the link is back (`failsafe_recovery_delay`) **and** the sticks move:
  |roll − 1500| + |pitch − 1500| + |yaw − 1500| ≥ `failsafe_stick_threshold` (default 50), read with
  `rxGetChannelValue()`, i.e. *with* RC overrides – an override of roll/pitch hides these sticks from the check. The
  ATMACA script therefore releases its stick overrides while "is failsafe" is true. `failsafe_throttle_low_delay`
  (0.1 s, default 0 = off): if the throttle has been low that long when the link is lost, INAV just disarms (drop).
- **Arming** (`navigation.c` `navigationIsBlockingArming`): refused while a navigation box is active – NAV RTH, WP,
  COURSE HOLD, CRUISE or **NAV POSHOLD** (ALTHOLD only on fixed wings) – "NAV is already active". Easy contains NAV
  POSHOLD, so the script holds SB in NORMAL while disarmed (verified in SITL: refused with SB on EASY, armed with
  the script).
- **Altitude hold and the throttle stick** (`navigation_multicopter.c` `setupMulticopterAltitudeController`,
  `adjustMulticopterAltitudeFromRCInput`; setting `nav_mc_althold_throttle` = STICK | MID_STICK | HOVER, default
  STICK, settings.yaml): the neutral point ("hold") is the throttle position when altitude hold engages (STICK; the
  mid stick if the throttle was low), the mid stick (`MID_STICK`, `rcLookupThrottleMid()`, i.e. the stick centre
  through the throttle curve) or `nav_mc_hover_thr` (HOVER). Inside ±`alt_hold_deadband` (default 50) the altitude is
  held; outside, the climb rate is proportional to the deflection and reaches ±`nav_mc_manual_climb_rate` at full
  stick. The setup runs again whenever altitude hold is re-entered (e.g. after RTH), so with STICK a centred stick
  does not mean "hold". → The script sets **`nav_mc_althold_throttle = MID_STICK`** (SCN-01 step 5): a centred stick
  holds the altitude, full low descends at exactly `nav_mc_manual_climb_rate`. Check on the bench that the
  transmitter sends 1500 µs at the throttle centre (Receiver tab).
- **RTH altitude** (`navigation.c` `updateDesiredRTHAltitude`): until an RTH starts, the target is updated every
  cycle; `AT_LEAST` = max(home + `nav_rth_altitude`, current altitude), `FIXED` = home + `nav_rth_altitude` (climbs or
  descends), and it is frozen when the RTH starts. Mode selection (`selectNavEventFromBoxModeInput`): forced RTH
  (failsafe) first, then the NAV RTH box, then WP, then NAV POSHOLD – so an RTH switch outranks Easy.
- Runtime (`logic_condition.c`): all slots every cycle in index order; a slot whose activator is false gets the
  value 0; RC overrides are cleared at the start of every cycle and set again by an active override LC;
  `logicConditionReset()` on arm and disarm (`fc_core.c`) clears all values, latches and timers.
- No LAND box exists among the flight modes (`rc_modes.h`). "Land in place" is therefore realised by forcing Easy
  mode (altitude hold) and a low throttle; the landing detector then disarms (see above).
- Settings used (unit, limits): `nav_rth_altitude` cm ≤ 65000; `nav_rth_alt_mode` CURRENT|EXTRA|FIXED|MAX|AT_LEAST;
  `nav_rth_climb_first` OFF|ON|ON_FW_SPIRAL; `nav_rth_trackback_mode` OFF|ON|FS; `nav_rth_trackback_distance`
  m 50–2000; `nav_rth_allow_landing` NEVER|ALWAYS|FS_ONLY; `nav_disarm_on_landing` OFF|ON;
  `nav_land_slowdown_minalt` cm 50–1000; `nav_land_minalt_vspd` cm/s 50–500; `nav_land_maxalt_vspd` cm/s 100–2000;
  `failsafe_procedure` LAND|DROP|RTH|NONE (default LAND); `failsafe_min_distance` cm 0–65000;
  `failsafe_min_distance_procedure` (default **DROP** → the script sets LAND); `failsafe_throttle_low_delay`
  0.1 s 0–300 (default 0); `nav_mc_althold_throttle` STICK|MID_STICK|HOVER (default STICK); `nav_manual_speed` cm/s 10–2000;
  `nav_mc_manual_climb_rate` cm/s 10–2000 (**`nav_manual_climb_rate` of the mock-up does not exist**: the SITL CLI
  answers "Invalid name"); `nav_max_altitude` cm 0–65000 (all NAV modes incl. altitude hold, 0 = off);
  `vbat_min_cell_voltage` 0.01 V 100–500.
- SITL check (`tools/sitl_paste.py`): the golden scripts of the guest and owner sets were accepted without an
  error, `logic` printed the same 37 / 40 conditions and every setting read back with its value, also after `save`
  and reboot. A negative control (`nav_manual_climb_rate`, slot 64, an unknown table value) was rejected.
- SITL flight check (`tools/sitl_hitl_check.py`, October 2026): SITL in configurator-only mode receives sensor data,
  RC channels and an RC-loss flag from a scripted fake simulator over the HITL interface (`MSP_SIMULATOR` v3,
  fc_msp.c `readMspSimulatorValues`; receiver type `SIM (SITL)`), and the real INAV code is observed over MSP
  (`MSP2_INAV_STATUS`, `MSP_RC`, `MSP_NAV_STATUS`, `MSP2_INAV_LOGIC_CONDITIONS_STATUS`). No physics: the drone is where
  the scenario puts it. Guest – Park v2: arming with SB on EASY; altitude breach → Easy, throttle 1000, roll/pitch
  1500, yaw free; RC loss → failsafe RTH with all stick overrides released; link back + **roll** stick → failsafe ends
  and the descent resumes; horizontal + altitude breach → RTH, release inside R − m, descent, release below H − m.
  Notes for Windows: HITL skips the sensor updates (gyro.c), so wait for calibration before enabling it; the SITL
  scheduler sleeps with `usleep()` and needs a 1 ms timer resolution (and an opt-out of Windows 11 timer throttling)
  or it runs at 64 Hz and refuses to arm with "system overloaded" – the tool does both for the SITL process it
  starts.

### ATMACA channel map assumed by the template (check against the EdgeTX models)
CH1–CH4 = AETR sticks (INAV default map), CH5 = SA arm (ExpressLRS), CH6 = SB (EASY low / NORMAL / SPORT; EASY must
select angle + position and altitude hold), CH7 = SC (FENCE ON low / FENCE OFF mid / CANCEL high), CH8 = SD (NAV RTH
active for 2000 µs), CH9 = SE (one-button landing, held high by the EdgeTX model while a landing is requested).
The guest template ignores SC, so the fence and battery return cannot be switched off from the transmitter
(NFR-R5). Deviations from the RAD caused by INAV 9.1: `docs/rad-deviations.md`.
