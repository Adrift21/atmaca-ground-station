# INAV facts verified so far (October 2026)

Verify again against the docs of the exact INAV version flashed on the drone before using any of these in a template.

## Flight controller target
- Board: GEPRC TAKER F405 BLS 60A V2 stack – STM32F405, ICM42688-P gyro, BMP280 barometer, **16 MB onboard blackbox
  flash**, 6 UARTs, firmware target name **GEPRCF405** (GEPRC product page).
- INAV has a `GEPRCF405` target (src/main/target/GEPRCF405): ICM426xx driver (covers ICM-42688-P), BMP280 baro,
  SPI flash via the M25P16 driver (which includes Winbond W25Q128 = 16 MB) and
  `ENABLE_BLACKBOX_LOGGING_ON_SPIFLASH_BY_DEFAULT`. The target was contributed for GEPRC's F405 boards; confirm on the bench
  that gyro, baro and flash are detected (Configurator → Setup / Blackbox tabs).

## Programming Framework (logic conditions)
Source: https://github.com/iNavFlight/inav/blob/master/docs/Programming%20Framework.md
- Operations: 13 = Sticky (A = set, B = reset), 18 = Set GVAR, 22 = Override arming safety, 38 = Override RC channel
  (A = channel, B = value)
- Operand types: 0 = Value, 1 = RC channel, 2 = Flight, 3 = Flight mode, 4 = Logic condition, 5 = GVAR / PID, 6 = Waypoints
- Flight operands: 1 = Home distance [m], 4 = Vbat [centi-volt], 7 = Current drawn [mAh], 8 = GPS sats,
  12 = Altitude [cm], 17 = Is armed, 22 = Is RTH, 24 = Is failsafe
- CLI line format (check in the docs of the target version): `logic <index> <enabled> <activator> <operation>
  <operandA type> <operandA value> <operandB type> <operandB value> <flags>`

## Failsafe
Source: https://github.com/iNavFlight/inav/blob/master/docs/Failsafe.md
- `failsafe_procedure` = DROP | LAND | RTH | NONE  → ATMACA uses RTH (never DROP)
- `failsafe_delay` (guard time), `failsafe_recovery_delay`, `failsafe_stick_threshold`
- `failsafe_min_distance` + `failsafe_min_distance_procedure` (e.g. LAND when close to home)

## Return to home
Source: https://github.com/iNavFlight/inav/wiki/Navigation-Mode:-Return-to-Home
- `nav_rth_altitude` (cm), `nav_rth_alt_mode`, `nav_rth_climb_first`
- `nav_rth_trackback_mode` = OFF | ON | FS, `nav_rth_trackback_distance` (max 2000 m)
- `nav_disarm_on_landing`, `nav_land_detect_sensitivity`
- Default behaviour: closer than 5 m from home → lands immediately

## INAV 8 notes
Source: https://github.com/iNavFlight/inav/releases/tag/8.0.0
- Geozones (inclusive/exclusive zones; actions AVOID, POS_HOLD, RTH, NONE) – fallback for the guest fence (RAD risk R4)
- DJI O4: `enable_broken_o4_workaround` setting mentioned in the release notes

## Blackbox
- Decoder: https://github.com/iNavFlight/blackbox-tools (`blackbox_decode`, outputs CSV + GPS CSV/GPX, `--merge-gps`, `--index`)
- 16 MB fills up faster at high logging rates: test once on the bench how many MB one minute uses at the chosen
  logging rate, then download and erase the flash after every session.
