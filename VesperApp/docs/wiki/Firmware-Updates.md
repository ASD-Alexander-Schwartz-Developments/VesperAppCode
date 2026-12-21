# Firmware Updates

The **Firmware Upgrades** tab downloads released device firmware and flashes it — through the docking station for the VT04 family and the Nanotag, or directly over USB for the KOL. A Vesper or Pipistrelle that already runs firmware 1.22 or later can also be flashed directly over its USB cable: with no docking station connected, select the unit, press Connect Device, then Flash — the app commands it into its bootloader the same way as a KOL.

![The Firmware Upgrades tab](images/tab-firmware-upgrades-1.2.1.png)

*The Firmware Upgrades tab: pick the device type, download a release from the feed, then Flash.*

## Getting firmware

1. Open **Firmware Upgrades** and pick your **device type** (VT04-VESPER, VT04-PP, KOL or Nanotag). The release list filters to that product, showing each release's **version**, name, the first line of its release notes and publish date. Select a release to read its full notes below the list (or hover over the line).
2. Select a release and press **Download**. Firmware comes from the official release feed over HTTPS and every download is integrity-checked (SHA-256) before it can be flashed. The release list itself is signed by ASD (VesperApp 1.4 and later): the app checks the signature before it shows any release.

**Messages you may see:**
- *The update list was refused: its signature is not valid. Nothing was downloaded.* — the list did not come unchanged from ASD (a proxy or filter that alters downloads, or a tampered copy). Nothing is installed. Try again later or on another network; if it stays, contact ASD.
- *Download refused: …* — the downloaded file did not match the checksum in the signed list; it was deleted and nothing was flashed. Download again.
- *The address … was refused: updates are read over HTTPS only.* — a custom feed address (`VESPERAPP_FIRMWARE_FEED`, `VESPERAPP_CDN_BASE`) is not HTTPS.

VT04-VESPER and VT04-PP share the same firmware — the board is auto-detected at runtime — so the same releases appear under both device types.

## Flashing a VT04-VESPER / VT04-PP

These devices flash over **USB DFU** using the ST system bootloader, and the whole boot-mode dance is automated by the [docking station](Docking-Station):

1. Connect the dock and seat the device in it.
2. With a downloaded release selected, press **Flash**.
3. The app powers the device through the dock, holds the boot-select line and pulses reset — the device re-appears as an ST DFU bootloader, the firmware is written and verified, and the device is reset back into normal operation.
4. The progress bar runs from entering the bootloader through writing to the final reset. When it completes, the device boots the new firmware.

Supported firmware file formats: `.dfu` (DfuSe), `.hex` (Intel HEX) and raw `.bin` images. Images are automatically padded and aligned to the STM32U5's 16-byte flash programming granularity before writing — no preparation of the file is needed.

**During the flash:** leave the device seated and the dock plugged in. If the process is interrupted or fails, the device cannot be bricked: the boot line is always restored and the device stays recoverable through its ROM bootloader — simply run the flash again.

**ST bootloader driver (Windows):** the flash needs the ST "STM32 Bootloader" USB driver. It is part of VesperApp and is installed by the VesperApp setup: Windows asks for administrator permission once, and may ask whether to trust software from STMicroelectronics. If the driver is missing when you press **Flash** (the permission was refused at setup, or VesperApp was updated from a version without the driver), the app offers to install it then. To install it by hand, right-click `STM32Bootloader.inf` in the `drivers\st-dfu` folder of the VesperApp installation and choose **Install**.

**First flash on a Windows machine:** the very first time the bootloader appears, Windows may take a while to bind its driver — the app waits up to 20 seconds.

## Flashing a KOL

The KOL flashes over the **same ST USB DFU bootloader**, but needs **no dock**: its firmware enters the bootloader on command.

1. Connect the KOL over USB, select it in the device list and press **Connect Device**.
2. In Firmware Upgrades pick the **KOL** device type, select the downloaded release and press **Flash**. (The **Upgrade Firmware** button on the device console takes you to the same page.)
3. The app commands the running firmware into the bootloader over its console, waits for the ST DFU device to appear, writes and verifies the image, and leaves the bootloader — the KOL restarts into the new firmware and is reconnected automatically in Idle mode.

Nothing is changed on the device when it enters the bootloader, so the process cannot brick it: if a flash is interrupted, unplugging and replugging the USB cable (or any reset) boots whatever firmware is in flash, and you simply run the flash again. If the KOL does not reappear on its own after a successful write, replug its cable.

Older KOL firmware that predates commanded bootloader entry will not acknowledge the command; flash such a unit once through the docking station (BOOT0/reset lines), after which the direct path works.

## Flashing a Nanotag

The Nanotag uses a USB-HID bootloader:

1. Insert the Nanotag into the docking station slot (TOP side up) and connect the dock.
2. Select the downloaded Nanotag release and press **Flash**.
3. The app commands the tag into its bootloader, erases the application area (this alone takes several seconds — the progress text says so), programs the image, verifies it with the bootloader's CRC check, and restarts the tag into the new firmware.

If an update is interrupted after the erase (cable pulled, app closed), the tag stays in **bootloader mode** and no longer appears in the device list. That is not a fault: connect it and press **Flash** again — the app detects the bootloader and programs it directly, no selection needed.

Nanotag firmware is distributed as Intel HEX (`.hex`) files.

## After flashing

- Reconnect / re-detect the device and confirm the reported firmware version.
- Device configurations are independent of firmware, but after a major firmware upgrade it is good practice to reload and re-save your configuration ([Configuration Editor](Configuration-Editor)) and run a [mic health check](Device-Tests).

