# Configuration Editor

The **Configuration** tab edits the JSON configuration that tells a device *what to record and when*. You can load a configuration from a file, adjust it, and save it back. Configuration files can also be opened straight from the [Recordings](Recordings) data browser — double-click a `.json` that the app recognises as a device configuration (e.g. the config imported alongside a device's recordings) and confirm.

![The Configuration tab](images/tab-configuration-1.2.1.png)

*The Configuration tab (device console collapsed): New / Open / Save and the device type on top, then the General settings and the schedule editor — here a daily schedule for a Vesper, with the entry count (6 / 150) above the list. The per-sensor driver settings follow below.*

## Example configurations

Ready-made configurations for KOL, Vesper, Pipistrelle and Nanotag are in the [LoggerConfig](https://github.com/ASD-Alexander-Schwartz-Developments/LoggerConfig) repository: bats at night with a sound trigger, birds at dawn and dusk, a soundscape on a duty cycle, GNSS tracking, each with the health logger on. Download a file, open it here with **Open configuration**, change the schedule times and rates for your deployment, and save or upload it. The repository's README says what each file does and what to check before a deployment.

## General device settings

| Setting | Meaning |
|---|---|
| **Device name** | Device name - used by the device to validate the configuration matches target device; this is autopopulated by Device pick |
| **Minimum hardware** | The hardware revision the configuration was made for (e.g. `4.0`). Informational: the firmware does not check it |
| **Allow magnet turn-off** | Whether a magnet may power the device down in the field (after activation). Vesper / Pipistrelle; a KOL has no magnet and ignores it. |
| **Battery capacity** | The fitted battery's capacity in mAh (informational, used for documentation - no real impact on execution) |
| **Power-on time/delay** | Optional delayed start, for every schedule type: after activation (magnet on Vesper / Pipistrelle / Nanotag, **Start Recording** on a KOL) the device stays off until this time, then starts its schedule — an absolute date/time or a relative delay (at most 31 days). Relative schedule entries count from the delayed start. Nanotag: firmware 1.39 or later |
| **Clock drift** | Fallback clock correction, the same for every unit, used only when the unit has no calibration of its own (a raw value for the clock's calibration register; the default `32999` speeds the clock up by 268 ppm, about 23 s/day). Calibrate each unit on the [Clock Calibration](Clock-Calibration) page instead; 0 = no correction |
| **RTC temperature compensation** | KOL / Vesper / Pipistrelle: periodically read the internal temperature sensor and correct the clock crystal's temperature drift. Off unless ticked; the optional curve steepness, turnover temperature and interval default to 34 ppb/°C², 25.0 °C and 600 s — see [Clock Calibration](Clock-Calibration) |

Selecting a device type pre-fills the device name and clock drift (Vesper, Pipistrelle and KOL use `32999`; Nanotag has none) — both can be adjusted before saving.

## Recording schedules

There are 4 types of schedules supported:

| Type | Behaviour |
|---|---|
| **Continuous** | Record continuously after activation while powered. Can be stopped manually via magnet if enabled on the General section (Vesper / Pipistrelle); a KOL stops when it is unplugged and connected to a computer. |
| **Daily** | Repeat the same time windows every 24HR; schedule runs 00:00 to 23:59 if entry should run over midnight, split it till 23:59 and after 00:00 |
| **Dated** | Run in specific calendar windows based on absolute dates |
| **Relative** | Windows relative to the date of activation (magnet, or **Start Recording** on a KOL), or to the end of the power-on delay when one is set, with entries given as a day offset and a time: **Day 0** is the start day itself, Day 1 the next day, up to Day 31. Written in config.json as `"2000-00-DD hh:mm:ss"` (DD = day offset) |


The same four types and the power-on delay apply to Vesper, Pipistrelle, KOL and Nanotag (Nanotag: firmware 1.39 or later behaves as the others; a dated or relative schedule stays in its last entry's state after its last entry).

A configuration contains one or more **schedule blocks** marked as **config0 (Off)**, **config1 (On)**, **config2 (On)**.
Blocks define when each sensor records, so you can, for example, record audio only at night while sampling environment sensors around the clock.  
The **Continuous** schedule type always uses **config1** block, while **Daily**, **Dated** and **Relative** schedule types use **config1** and **config2** blocks as needed.

**Number of entries.** The count next to the list (for example `6 / 150`) shows the entries used and the most the selected device holds: 150 on a Vesper or Pipistrelle (firmware 1.22 or later), 64 on a KOL, 31 on a Nanotag. The editor adds no entry beyond that, and a configuration opened with more cannot be saved until entries are deleted.

Schedule is edited in the **Schedule** tab, which shows a visual representation of the schedule blocks. The schedule consists of array of JSON objects where each object represents a change in state entry, and you can also edit the JSON directly.
![Daily Schedule Example](images/schedule-example-daily-1.2.1.png)  
This example shows a daily schedule with two blocks: **config1** (On) from 10:15 to 18:10, and **config2** (On) from 23:00 to 06:00. The rest of the time the device is in **config0** (Off) state. Note - to defined overnight rollover, the schedule split from 23:00 to 23:59 and from 00:01 to 06:00.  
Same can be achieved with manually editing the JSON schedule array, for example:
```json
[
    {"time":"2000-07-07 00:01:00","config":2},
    {"time":"2000-07-07 06:00:00","config":0},
    {"time":"2000-07-07 10:15:00","config":1},
    {"time":"2000-07-07 18:10:00","config":0},
    {"time":"2000-07-07 23:00:00","config":2},
    {"time":"2000-07-07 23:59:00","config":0}
]
```

## Sensor drivers

Each sensor on the device is configured through its **driver** entry — sampling rate, gain, channel selection and other per-sensor options. The property editor renders every driver's options directly from the device's own metadata, so new sensor types appear automatically with the correct choices. Typical drivers include the audio front-end, IMU, the biopotential boards (EXG48, EXG2, and EEG2 / EMG2 / ECG2 — pick the entry named after the fitted board, the decoder takes the board's pre-amplifier gain from it), environmental sensors (TPRH31), ambient light (ALS3001D), analog inputs (DAQ24), the thermal camera, proximity, the status LED and the health logger.

**EXG48 sample rate.** Choose Off or a rate from 4 kSPS down to 500 SPS; 250 SPS is available in low-power mode only. Switching **Enable High Performance Mode** keeps the chosen rates (250 SPS becomes 500 SPS in high resolution). Higher rates are not offered because the unit cannot store them without losing samples; even at 2 and 4 kSPS some samples are lost while the unit writes to its memory (bench: about 0.2 % at 2 kSPS and 0.6 % at 4 kSPS), so use the lowest rate your signal needs — the [recording check](Recordings) shows the rate each file actually recorded. Configurations saved with earlier VesperApp versions may hold a different rate from the one the editor showed: the old list turned the board off for "8 kSPS" and recorded 2× (low-power mode) or 4× (high resolution) the other rates. Opening such a configuration lowers any rate above 4 kSPS to 4 kSPS; check the EXG48 rate and save it again.

Every driver pane has the same layout: **Standard configuration** first (sample rate, window length and rate per config, LED), then the sensor's own groups, then **Advanced configuration** (file size, reserved options). Each number field shows its unit and a short note under it.

**Units of the sample field.** The firmware reads it differently per sensor, and the editor labels it accordingly:

| Label | Unit | Drivers |
|---|---|---|
| *Sample Period [n] (ms)* | time between samples, in ms | GNSS (ACLYS), TPRH31, ALS3001D, DAQ24, thermal camera, ProxTit, LED, LOGGER |
| *Sample Rate [n] (Hz)* | samples per second | IMU10, IMU10HT, Nanotag accelerometer |
| *Sample Rate [n]* (list) | pick from the list | microphones (Hz), EXG (the board's rate codes) |

**File Size** is always a multiple of 64 KB (65,536 bytes): the largest buffer the firmware writes at once and a whole number of allocation clusters, so every file ends on a full buffer. Other values are rounded to the nearest multiple. 0, or a value below the sensor's minimum, gives the minimum: 8 MB for the microphones, 2 MB for the IMU. GNSS and the thermal camera do not use it.

**Analog inputs (DAQ24)** — Vesper and Pipistrelle, firmware 1.22 or later. Four inputs, 0 V to the board supply (3.0 V; the converter full scale is ±4.096 V); tick the inputs to record (none ticked = all four). Sample Period at least 10 ms. Files `/daq/<n>S.BIN`, decoded on import to `DAQ\*.csv` in volts.

**Status LED (heartbeat)** — Vesper and Pipistrelle. With the LED driver in the configuration, the LED flashes once every *Sample Period* ms while that configuration runs, each flash *Flash Length* (window length) ms long (30 ms when 0). With Sample Period 0 the LED is on for Flash Length every Window Rate. It replaces the LED's normal activity indications for that configuration.

For the KOL's microphone array, the channel configuration (1, 2 or 4 microphones) is part of the audio driver settings.

**Health logger (LOGGER).** An optional driver on KOL, Vesper, Pipistrelle and Nanotag (firmware 1.35 or later; it takes one of the Nanotag's four sensor slots) that
 records the unit's own health next to the sensor data. *Sample Period [1]/[2]* is the time between samples in ms for each configuration (minimum 1 s; 0 = no samples). Tick what each sample holds — **Battery** (Vesper / Pipistrelle / Nanotag: the cell in mV; KOL: the battery-sense pin in mV, half the battery after its diode; −2 = above range, a KOL on USB), **MCU temperature**, **RTC correction**, **Sampling sensors** — and choose the **Log level**: *Off*, *Errors*, *Warnings* (and errors) or *Debug* (everything, including every recording window). Events are short codes (start-up and reset cause, recording start and stop, schedule changes, storage and reading failures, clock corrections), named when the file is decoded. The logger writes about one 512-byte block per 20 samples, so a one-minute period costs almost nothing in battery or storage. It does not count as a sensor: a configuration still needs a real sensor to record.

![The KOL sensor settings](images/config-kol-sensor-1.2.1.png)

*The KOL sensor's settings: sample rate and duty cycle per configuration, number of microphones, high-pass filter and gain (each with **Solve**), the sound trigger with its **Helper**, and the file size.*

**Microphone sample rate, gain and high-pass filter (KOL, Vesper, Pipistrelle).** Pick the sample rates from the list (4 kHz – 400 kHz). The unit chooses the best digital filter for each rate itself — there is no filter setting to get wrong. Most rates are exact; the 44.1 kHz family and 250 / 256 / 384 kHz run at the closest rate the 4.8 MHz microphone clock allows, shown next to the value and stored in the recording header. The **gain** applies to *Sample Rate [1]* (or [2] if [1] is off); the unit keeps the same loudness at the other rate (and, on the KOL, in Live Audio) with KOL firmware 1.8 / Vesper and Pipistrelle firmware 1.22 or later.

Press **Solve** next to a rate, the gain or the high-pass filter. A window explains, for each sample rate: the exact rate, the filter, the loudest sound before clipping (dB SPL) and whether quiet sounds stay above the recording's noise floor — with better nearby rates where one is approximate. It also lists the **cut-off frequency of every high-pass setting** at your rates (the settings are fractions of the sample rate, so the same setting means 1.9 kHz at 200 kHz but 456 Hz at 48 kHz), marking the current and the recommended one: the highest cut-off up to 2 kHz for ultrasonic rates (keeps every bat call, removes wind and handling rumble) and up to 50 Hz for audio rates. **Use recommended gain** sets a full-scale sound to about +6 dBFS (clipping near 114 dB SPL); **Use recommended high-pass filter** applies the advice.

**Sample-rate advice.** Some rates (32, 44.1, 96, 192, 250 and 400 kHz) run without the full anti-aliasing filter: sound above the band folds back into the recording. Solve marks them with a warning and how much the folded sound is reduced, and **Use recommended sample rate** switches to the next rate that is exact and has the full filter (48, 100, 200 or 300 kHz) at the same loudness. The usable band of each recording is also noted next to its WAV ([Recordings](Recordings)).

**Sound-triggered recording.** The *Start level* row in the **Sound trigger** group is the switch: *Off* records continuously; any level records only when a sound is that much louder than the background (or louder than a fixed dB SPL). The window rows then become *Hold after sound* and *Pre-trigger* per config. Press **Helper** next to Start level to set rate, gain, high-pass filter and trigger for bats, birds, insects or soundscapes in one step. Needs KOL firmware 1.8 / Vesper and Pipistrelle firmware with sound triggering; older firmware keeps recording continuously.

Configurations saved by older versions are converted on opening to the same loudness where possible; a rate no longer offered moves to the nearest listed one. Solve shows what was converted.

## Saving and applying

- **Save** writes the configuration JSON — to a file, or to the connected device.
- Configurations are portable: you can prepare them offline and apply them to a whole batch of devices at the bench.
