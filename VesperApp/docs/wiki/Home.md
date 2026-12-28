# VesperApp

**VesperApp** is the cross-platform open source desktop suite (Windows, macOS¹, Linux²) for working with ASD (https://www.asd-tech.com) scientific data loggers, tags, wildlife monitoring and other devices like [Vesper](https://asd-tech.com/product/vt04-vesper/), [Pipistrelle](https://asd-tech.com/product/vt04-pp/), [KOL](https://asd-tech.com/product/vt04-kol-dk/), [Nanotag](https://asd-tech.com/product/sp04-nanotag/) and more, combined together with the **ASD Docking Station** and other tools.
This documentation is not a substitute for the official user manuals of the devices, which are available on the ASD website not for picking up the right product(s) for the right task, please [contact us](https://asd-tech.com/contact-us/).  

*This documentation is a work in progress. If you find something missing or unclear, please [open an issue](https://github.com/ASD-Alexander-Schwartz-Developments/VesperAppCode/issues)*

**VesperApp** is designed to be a one-stop solution for managing your devices and their data.
From one application you can:

- **Configure devices** — recording schedules, sensor drivers and power behaviour — through a guided configuration editor.
- **Import, parse and decode recordings** from a device's storage into WAV audio, CSV sensor data, thermal-camera images and GNSS position fixes.
- **Test hardware** with built-in per-sensor checks (microphone health, add-on sensors, live thermal camera view, GNSS/RF self-test).
- **Set and calibrate each unit's clock** against internet time — see [Clock Calibration](Clock-Calibration).
- **Listen live** to a KOL's four microphones, a Vesper's or Pipistrelle's microphone (firmware 1.22+) or your PC microphone with a scope, spectrum analyser and spectrogram, adjust the device's microphone parameters on the fly and try sound recognition — see [Live View](Live-View).
- **Update firmware** on devices through the docking station, and keep the app itself and its plugins up to date.

![A tour of the main tabs of VesperApp](images/app-tour-1.2.1.gif)

*A quick tour of the main tabs: Recordings, Configuration, Device Tests, Clock, Firmware Upgrades and Help.*

## Where to start

| I want to… | Read |
|---|---|
| Install the app and set it up | [Getting Started](Getting-Started) |
| Understand the hardware | [Docking Station](Docking-Station) · [Supported Devices](Supported-Devices) |
| Get data off a device | [Recordings](Recordings) |
| Decode GNSS snapshots | [GNSS Decoding](GNSS-Decoding) |
| Configure a device's schedule | [Configuration Editor](Configuration-Editor) |
| Start from an example configuration | [LoggerConfig](https://github.com/ASD-Alexander-Schwartz-Developments/LoggerConfig) (examples for KOL, Vesper, Pipistrelle, Nanotag) |
| Check microphones, add-on sensors, the thermal camera or GNSS | [Device Tests](Device-Tests) |
| See and hear the microphones live | [Live View](Live-View) |
| Set a unit's clock and calibrate it | [Clock Calibration](Clock-Calibration) |
| Check a Nanotag's storage, configuration and console | [Supported Devices](Supported-Devices) (Nanotag) |
| Update device firmware | [Firmware Updates](Firmware-Updates) |
| Update the app or plugins | [Software Updates and Plugins](Software-Updates-and-Plugins) |
| Change app preferences | [Settings](Settings) |
| Read a device's health log | [Log Codes](Log-Codes) |
| Fix a problem | [Troubleshooting and FAQ](Troubleshooting-and-FAQ) |

## About this documentation

These pages document the VesperApp host software and the accompanying docking-station hardware. The same content is available inside the application under **Help** (fetched live from this wiki also hosted at: https://github.com/ASD-Alexander-Schwartz-Developments/VesperAppCode/wiki, with an offline cache).

![The in-app Help tab](images/tab-help-1.2.1.png)

*The Help tab, here on the Log Codes page.*

¹ macOS support is by cross-platform design and is not verified or guaranteed.

² Linux support is by cross-platform design and only partially verified, on the latest Ubuntu LTS.

VesperApp is an open-core application: the shell, device protocols and recording pipeline are open source, while cloud sync and the GNSS decoder ship as optional proprietary plugins. See the repository's `docs/ARCHITECTURE.md` for the developer-facing design document.
