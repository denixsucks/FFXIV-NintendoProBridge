# Nintendo Pro Bridge

A Dalamud plugin that lets FFXIV recognize and use official Nintendo Switch Pro and Switch 2 Pro Controllers.

Fork of [Luckyumimi/FFXIV-NintendoProBridge](https://github.com/Luckyumimi/FFXIV-NintendoProBridge). This one also works on Linux (Wine) with the hid-switch2 kernel driver, and A confirms / B cancels outside the cross hotbar like the Switch 2 version of the game.

The plugin reads the controller directly and operates only inside the FFXIV process. No driver, virtual controller, or administrator access is required.

## Example

![Nintendo Pro Bridge settings window example](example.png)

## Features

- USB and Bluetooth support for the Switch Pro Controller.
- USB support for the Switch 2 Pro Controller.
- Automatic or manual selection of the Pro Controller to use.
- Configurable FFXIV button mappings for the Switch 2 Pro C, GL, and GR buttons.
- Optional A/B and X/Y swaps.
- Independent deadzone settings for both sticks.
- Center and full-range calibration with 8 independently recorded endpoints for each stick.
- Game rumble support with a test button in the settings window.
- A confirms and B cancels in menus, buttons keep their position on the cross hotbar.

## Installation

Add this URL to Dalamud's custom plugin repositories:

```text
https://raw.githubusercontent.com/denixsucks/MyDalamudPlugins/main/pluginmaster.json
```

Search for and install `Nintendo Pro Bridge`.

## Usage

Connect the controller and start the game. Use `/npro` to open or close the settings window.

Rumble is enabled by default. It can be disabled or tested from the settings window. In-game rumble strength is controlled by FFXIV's gamepad settings.

If full stick movement does not reach normal speed, run center calibration first. Then start full-range calibration, rotate both sticks around their complete outer edge, and select Finish.

## Limitations

- Official Nintendo Switch Pro and Switch 2 Pro Controllers only.
- Bluetooth is not currently supported for the Switch 2 Pro Controller.
- Gyroscope, accelerometer, and NFC data are ignored.

## Linux

Install the hid-switch2 driver (`hid-switch2-dkms` on the AUR), give your user access to the controller's hidraw node with a udev rule, keep Steam off the controller, and add this to the Wine prefix:

```
HKLM\System\CurrentControlSet\Services\winebus
EnableHidraw (REG_MULTI_SZ) = 057E:2069
```

For Nintendo button icons pick ABXY (Type 3) in the game's gamepad settings.
